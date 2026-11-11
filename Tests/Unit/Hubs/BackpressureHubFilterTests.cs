using System.Diagnostics;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.Hubs;
using Xunit;

namespace SailNexus.Tests.Unit.Hubs;

/// <summary>
/// Coverage for the SignalR backpressure trio in <c>Hubs/BackpressureHubFilter.cs</c>:
/// <see cref="BackpressureState"/> (the token bucket + per-method coalescing ring),
/// <see cref="BackpressureRegistry"/> (per-connection identity) and
/// <see cref="BackpressureHubFilter"/> (the globally-registered IHubFilter that every
/// hub invocation passes through).
///
/// Nothing here sleeps or reads the wall clock for a pass/fail decision. The outbound
/// bucket only ever REFILLS, so a synchronous burst deterministically exhausts it, and
/// the inbound bucket starts EMPTY, so its first call is deterministically rejected.
///
/// Two current behaviours are PINNED as defects (see the NOTE comments): the inbound
/// bucket's cold start, and the coalescing ring that never drains. Both are reported,
/// not fixed — a fix must break the pinning test by design.
/// </summary>
[Trait("Category", "Unit")]
public class BackpressureHubFilterTests
{
    // ------------------------------------------------------------------
    // BackpressureState — outbound token bucket
    // ------------------------------------------------------------------

    [Fact]
    public void TryConsumeOutbound_AllowsExactlyOneSecondsWorthOfPermits_ThenRejects()
    {
        var state = new BackpressureState();

        for (var i = 0; i < BackpressureState.OutboundPermitsPerSecond; i++)
        {
            Assert.True(state.TryConsumeOutbound(), $"permit {i} should have been granted");
        }

        Assert.False(state.TryConsumeOutbound());
        Assert.Equal(100, BackpressureState.OutboundPermitsPerSecond);
        Assert.Equal(100L, state.OutboundSent);
    }

    [Fact]
    public void TryConsumeOutbound_RejectedCalls_DoNotIncrementOutboundSent()
    {
        var state = new BackpressureState();
        for (var i = 0; i < 100; i++) state.TryConsumeOutbound();

        for (var i = 0; i < 10; i++) Assert.False(state.TryConsumeOutbound());

        Assert.Equal(100L, state.OutboundSent);
        // The outbound bucket does not touch the drop/coalesce counters — those belong
        // to EnqueueCoalesce.
        Assert.Equal(0L, state.OutboundDropped);
        Assert.Equal(0L, state.OutboundCoalesced);
    }

    [Fact]
    public void FreshState_HasAllCountersAtZeroAndAFullOutboundBucket()
    {
        var state = new BackpressureState();

        Assert.Equal(0L, state.OutboundSent);
        Assert.Equal(0L, state.OutboundDropped);
        Assert.Equal(0L, state.OutboundCoalesced);
        Assert.Equal(0L, state.InboundDropped);
        Assert.True(state.TryConsumeOutbound());
        Assert.Equal(1L, state.OutboundSent);
    }

    [Fact]
    public void OutboundBucketsAreIndependentPerStateInstance()
    {
        var a = new BackpressureState();
        var b = new BackpressureState();

        for (var i = 0; i < 100; i++) a.TryConsumeOutbound();

        Assert.False(a.TryConsumeOutbound());
        Assert.True(b.TryConsumeOutbound());
        Assert.Equal(100L, a.OutboundSent);
        Assert.Equal(1L, b.OutboundSent);
    }

    // ------------------------------------------------------------------
    // BackpressureState — inbound token bucket
    // ------------------------------------------------------------------

    /// <summary>
    /// NOTE — PINNED DEFECT. <c>_inboundTokens</c> has no initialiser (the outbound
    /// bucket is seeded with <c>_tokens = OutboundPermitsPerSecond</c>), so the inbound
    /// bucket starts EMPTY and only reaches its first whole token after 1/200s = 5ms.
    /// A client that invokes a hub method within ~5ms of connecting is rejected with
    /// HubException on its very first call. Reported, not fixed — initialising
    /// <c>_inboundTokens</c> to <c>permitsPerSecond</c> must fail this test by design.
    /// </summary>
    [Fact]
    public void TryConsumeInbound_FirstCallOnAFreshState_IsRejected_PinnedColdStartDefect()
    {
        var state = new BackpressureState();

        Assert.False(state.TryConsumeInbound(200));

        // Contrast: the outbound bucket on the very same instance starts full.
        Assert.True(state.TryConsumeOutbound());
    }

    [Fact]
    public void TryConsumeInbound_RefillIsProportionalToThePermitRate()
    {
        var state = new BackpressureState();

        // Spin (not sleep) until the monotonic timer has advanced at least one tick, so
        // the refill term is strictly positive. At int.MaxValue permits/second one tick
        // is worth billions of tokens, so the bucket is full by the first call.
        var start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetTimestamp() == start) { }

        Assert.True(state.TryConsumeInbound(int.MaxValue));
    }

    [Fact]
    public void TryConsumeInbound_ZeroPermitRate_NeverGrantsATokenAndNeverThrows()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 5; i++)
        {
            Assert.False(state.TryConsumeInbound(0));
        }
        // The inbound path never touches InboundDropped itself — the filter owns that.
        Assert.Equal(0L, state.InboundDropped);
    }

    [Fact]
    public void InboundAndOutboundBuckets_AreSeparateAccounts()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 100; i++) Assert.True(state.TryConsumeOutbound());
        Assert.False(state.TryConsumeOutbound());

        // Draining the outbound bucket did not credit the inbound one (and vice versa).
        Assert.False(state.TryConsumeInbound(200));
        Assert.Equal(100L, state.OutboundSent);
    }

    // ------------------------------------------------------------------
    // BackpressureState — the per-method coalescing ring
    // ------------------------------------------------------------------

    [Fact]
    public void EnqueueCoalesce_FirstFiftySlotsAreFree_FiftyFirstCoalesces()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 50; i++)
        {
            Assert.True(state.EnqueueCoalesce("ReceiveProgress"));
        }

        Assert.Equal(0L, state.OutboundCoalesced);
        Assert.Equal(50L, state.OutboundDropped);

        Assert.False(state.EnqueueCoalesce("ReceiveProgress"));

        Assert.Equal(1L, state.OutboundCoalesced);
        Assert.Equal(51L, state.OutboundDropped);
    }

    /// <summary>
    /// NOTE — PINNED DEFECT #1 (ring never drains). <c>RingBuffer._count</c> is only ever
    /// incremented; nothing decrements it when the burst subsides. After 50 coalesced
    /// messages for one method name, that connection coalesces that method FOREVER.
    ///
    /// NOTE — PINNED DEFECT #2 (double-counted metric). <c>EnqueueCoalesce</c> increments
    /// <c>OutboundDropped</c> on EVERY call, including the free-slot calls that were NOT
    /// dropped, so the metric over-reports by exactly the number of buffered slots.
    ///
    /// Both reported, not fixed.
    /// </summary>
    [Fact]
    public void EnqueueCoalesce_RingNeverDrains_EvenAfterSuccessfulOutboundSends_PinnedDefect()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 51; i++) state.EnqueueCoalesce("m");
        Assert.Equal(1L, state.OutboundCoalesced);

        // A whole second's worth of successful sends in between changes nothing: the
        // ring has no drain path.
        for (var i = 0; i < 100; i++) Assert.True(state.TryConsumeOutbound());

        Assert.False(state.EnqueueCoalesce("m"));
        Assert.Equal(2L, state.OutboundCoalesced);
        Assert.Equal(52L, state.OutboundDropped);
        Assert.Equal(100L, state.OutboundSent);
    }

    [Fact]
    public void EnqueueCoalesce_RingsArePerMethodAndIndependent()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 51; i++) state.EnqueueCoalesce("A");
        Assert.Equal(1L, state.OutboundCoalesced);

        Assert.True(state.EnqueueCoalesce("B"));

        Assert.Equal(1L, state.OutboundCoalesced);
        Assert.Equal(52L, state.OutboundDropped);
    }

    [Fact]
    public void EnqueueCoalesce_MethodNamesAreCaseSensitive()
    {
        var state = new BackpressureState();

        for (var i = 0; i < 51; i++) state.EnqueueCoalesce("ReceiveProgress");
        Assert.Equal(1L, state.OutboundCoalesced);

        // A differently-cased name is a DIFFERENT ring (ordinal dictionary keys).
        Assert.True(state.EnqueueCoalesce("receiveprogress"));
        Assert.Equal(1L, state.OutboundCoalesced);
    }

    [Fact]
    public void EnqueueCoalesce_EmptyMethodName_GetsItsOwnRingAndDoesNotThrow()
    {
        var state = new BackpressureState();

        Assert.True(state.EnqueueCoalesce(""));
        Assert.True(state.EnqueueCoalesce("real"));
        Assert.Equal(2L, state.OutboundDropped);
        Assert.Equal(0L, state.OutboundCoalesced);
    }

    [Fact]
    public void EnqueueCoalesce_IsThreadSafe_TotalDropCountIsConserved()
    {
        var state = new BackpressureState();
        const int threads = 8;
        const int perThread = 100;

        Parallel.For(0, threads, _ =>
        {
            for (var i = 0; i < perThread; i++) state.EnqueueCoalesce("shared");
        });

        // Every call increments Dropped exactly once; the 50 free slots are the only
        // calls that do NOT increment Coalesced.
        Assert.Equal((long)(threads * perThread), state.OutboundDropped);
        Assert.Equal((long)(threads * perThread) - 50L, state.OutboundCoalesced);
    }

    // ------------------------------------------------------------------
    // BackpressureRegistry
    // ------------------------------------------------------------------

    [Fact]
    public void Registry_RegisterThenGet_ReturnsTheSameInstance()
    {
        var registry = new BackpressureRegistry();

        var registered = registry.Register("c1");

        Assert.Same(registered, registry.Get("c1"));
        Assert.Same(registered, registry.GetOrCreate("c1"));
        // Register is get-or-add: re-registering must NOT reset the live counters.
        Assert.Same(registered, registry.Register("c1"));
    }

    [Fact]
    public void Registry_ReRegisteringAnActiveConnection_PreservesItsCounters()
    {
        var registry = new BackpressureRegistry();
        var state = registry.Register("c1");
        state.TryConsumeOutbound();

        var again = registry.Register("c1");

        Assert.Same(state, again);
        Assert.Equal(1L, again.OutboundSent);
    }

    [Fact]
    public void Registry_Unregister_ReturnsTheStateOnceThenNull()
    {
        var registry = new BackpressureRegistry();
        var state = registry.Register("c1");

        Assert.Same(state, registry.Unregister("c1"));
        Assert.Null(registry.Get("c1"));
        Assert.Null(registry.Unregister("c1"));
    }

    [Fact]
    public void Registry_RegisterAfterUnregister_ProducesAFreshStateWithZeroedCounters()
    {
        var registry = new BackpressureRegistry();
        var first = registry.Register("c1");
        for (var i = 0; i < 10; i++) first.TryConsumeOutbound();
        registry.Unregister("c1");

        var second = registry.Register("c1");

        Assert.NotSame(first, second);
        Assert.Equal(0L, second.OutboundSent);
        Assert.Equal(10L, first.OutboundSent);
    }

    [Fact]
    public void Registry_GetOnAnUnknownConnection_ReturnsNull_ButGetOrCreateMaterialises()
    {
        var registry = new BackpressureRegistry();

        Assert.Null(registry.Get("ghost"));

        var created = registry.GetOrCreate("ghost");

        Assert.NotNull(created);
        Assert.Same(created, registry.Get("ghost"));
        Assert.Same(created, registry.GetOrCreate("ghost"));
    }

    [Fact]
    public void Registry_ConnectionIdsAreOrdinalAndCaseSensitive()
    {
        var registry = new BackpressureRegistry();
        var lower = registry.Register("abc");

        Assert.NotSame(lower, registry.Register("ABC"));
        Assert.Null(registry.Get("ab"));
    }

    [Fact]
    public void Registry_ConcurrentGetOrCreate_YieldsOneSharedInstance()
    {
        var registry = new BackpressureRegistry();
        var results = new BackpressureState[32];

        Parallel.For(0, 32, i => results[i] = registry.GetOrCreate("race"));

        foreach (var s in results) Assert.Same(results[0], s);
    }

    // ------------------------------------------------------------------
    // BackpressureHubFilter
    // ------------------------------------------------------------------

    [Fact]
    public async Task InvokeMethodAsync_UnregisteredConnection_IsNeverRateLimited()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        var sentinel = new object();
        var invocations = 0;

        var result = await filter.InvokeMethodAsync(
            CreateInvocationContext("never-registered"),
            _ => { invocations++; return ValueTask.FromResult<object?>(sentinel); });

        Assert.Equal(1, invocations);
        Assert.Same(sentinel, result);
        // No state was conjured for an unknown connection by the inbound path.
        Assert.Null(registry.Get("never-registered"));
    }

    [Fact]
    public async Task InvokeMethodAsync_NullReturningHubMethod_PropagatesNull()
    {
        var filter = CreateFilter(new BackpressureRegistry());

        var result = await filter.InvokeMethodAsync(
            CreateInvocationContext("anon"),
            _ => ValueTask.FromResult<object?>(null));

        Assert.Null(result);
    }

    [Fact]
    public async Task InvokeMethodAsync_SaturatedInboundBucket_ThrowsHubExceptionAndSkipsTheHubMethod()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        // The inbound bucket starts empty and refills at 200/s. Freezing the bucket
        // clock right after Register keeps it empty for as long as the test takes —
        // before that, the invocation had to reach the filter within 5ms of Register,
        // and a busy CI runner (CI - Build and Test on 3d07feaa) missed that window.
        var context = CreateInvocationContext("c1");
        await WarmUpAsync(filter);
        var invocations = 0;
        HubException? caught = null;

        var state = registry.Register("c1");
        state.FreezeClock();
        try
        {
            await filter.InvokeMethodAsync(
                context,
                _ => { invocations++; return ValueTask.FromResult<object?>(new object()); });
        }
        catch (HubException ex)
        {
            caught = ex;
        }

        Assert.NotNull(caught);
        Assert.Equal("Rate limit exceeded", caught!.Message);
        Assert.Equal(0, invocations);
        Assert.Equal(1L, state.InboundDropped);
        // The inbound path must not pollute the outbound counters.
        Assert.Equal(0L, state.OutboundSent);
        Assert.Equal(0L, state.OutboundDropped);
    }

    [Fact]
    public async Task InvokeMethodAsync_FirstRejectionIsLoggedAsAWarningNamingTheHubAndMethod()
    {
        var registry = new BackpressureRegistry();
        var logger = new Mock<ILogger<BackpressureHubFilter>>();
        var filter = new BackpressureHubFilter(registry, logger.Object);
        var context = CreateInvocationContext("c1", nameof(TestHub.Ping));
        await WarmUpAsync(filter);
        logger.Invocations.Clear();
        HubException? caught = null;

        // Same race as the saturated-bucket test above: freeze the clock so the
        // empty bucket stays empty.
        registry.Register("c1").FreezeClock();
        try
        {
            await filter.InvokeMethodAsync(context, _ => ValueTask.FromResult<object?>(null));
        }
        catch (HubException ex)
        {
            caught = ex;
        }

        Assert.NotNull(caught);
        // InboundDropped % 100 == 1 — the very first drop is always logged, exactly once.
        VerifyWarningCount(logger, 1);
        MockHelpers.VerifyLogCalled(logger, LogLevel.Warning, "dropped inbound hub invocation");
        MockHelpers.VerifyLogCalled(logger, LogLevel.Warning, "Ping");
        MockHelpers.VerifyLogCalled(logger, LogLevel.Warning, "TestHub");
    }

    [Fact]
    public async Task OnConnectedAsync_RegistersTheConnectionAndCallsNextExactlyOnce()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        var calls = 0;

        await filter.OnConnectedAsync(
            CreateLifetimeContext("c9"),
            _ => { calls++; return Task.CompletedTask; });

        Assert.Equal(1, calls);
        Assert.NotNull(registry.Get("c9"));
    }

    [Fact]
    public async Task OnConnectedAsync_TwiceForOneConnection_KeepsTheOriginalState()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        Task Next(HubLifetimeContext _) => Task.CompletedTask;

        await filter.OnConnectedAsync(CreateLifetimeContext("c9"), Next);
        var first = registry.Get("c9");
        first!.TryConsumeOutbound();
        await filter.OnConnectedAsync(CreateLifetimeContext("c9"), Next);

        Assert.Same(first, registry.Get("c9"));
        Assert.Equal(1L, registry.Get("c9")!.OutboundSent);
    }

    [Fact]
    public async Task OnDisconnectedAsync_UnregistersAndForwardsTheSameExceptionInstance()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        registry.Register("c9");
        var boom = new InvalidOperationException("transport died");
        Exception? captured = null;
        var calls = 0;

        await filter.OnDisconnectedAsync(
            CreateLifetimeContext("c9"),
            boom,
            (_, ex) => { calls++; captured = ex; return Task.CompletedTask; });

        Assert.Equal(1, calls);
        Assert.Same(boom, captured);
        Assert.Null(registry.Get("c9"));
    }

    [Fact]
    public async Task OnDisconnectedAsync_NullException_IsForwardedAsNull()
    {
        var registry = new BackpressureRegistry();
        var filter = CreateFilter(registry);
        registry.Register("c9");
        Exception? captured = new InvalidOperationException("should be overwritten");

        await filter.OnDisconnectedAsync(
            CreateLifetimeContext("c9"),
            null,
            (_, ex) => { captured = ex; return Task.CompletedTask; });

        Assert.Null(captured);
        Assert.Null(registry.Get("c9"));
    }

    [Fact]
    public async Task OnDisconnectedAsync_UnknownConnection_StillCallsNextAndDoesNotThrow()
    {
        var registry = new BackpressureRegistry();
        var logger = new Mock<ILogger<BackpressureHubFilter>>();
        var filter = new BackpressureHubFilter(registry, logger.Object);
        var calls = 0;

        await filter.OnDisconnectedAsync(
            CreateLifetimeContext("never-seen"),
            null,
            (_, _) => { calls++; return Task.CompletedTask; });

        Assert.Equal(1, calls);
        VerifyInformationCount(logger, 0);
    }

    [Fact]
    public async Task OnDisconnectedAsync_QuietConnection_LogsNoSummary()
    {
        var registry = new BackpressureRegistry();
        var logger = new Mock<ILogger<BackpressureHubFilter>>();
        var filter = new BackpressureHubFilter(registry, logger.Object);
        var state = registry.Register("c9");
        state.TryConsumeOutbound(); // sent, but nothing dropped or coalesced

        await filter.OnDisconnectedAsync(
            CreateLifetimeContext("c9"), null, (_, _) => Task.CompletedTask);

        VerifyInformationCount(logger, 0);
    }

    [Fact]
    public async Task OnDisconnectedAsync_ConnectionThatDroppedMessages_LogsTheSummaryOnce()
    {
        var registry = new BackpressureRegistry();
        var logger = new Mock<ILogger<BackpressureHubFilter>>();
        var filter = new BackpressureHubFilter(registry, logger.Object);
        var state = registry.Register("c9");
        state.EnqueueCoalesce("ReceiveProgress"); // OutboundDropped == 1

        await filter.OnDisconnectedAsync(
            CreateLifetimeContext("c9"), null, (_, _) => Task.CompletedTask);

        VerifyInformationCount(logger, 1);
        MockHelpers.VerifyLogCalled(logger, LogLevel.Information, "Backpressure: connection closed");
    }

    // ------------------------------------------------------------------
    // Harness
    // ------------------------------------------------------------------

    private static BackpressureHubFilter CreateFilter(BackpressureRegistry registry)
        => new(registry, new Mock<ILogger<BackpressureHubFilter>>().Object);

    /// <summary>
    /// Forces the JIT of the filter's async invocation path on an UNREGISTERED
    /// connection (which is never rate-limited and never touches the registry), so a
    /// subsequent Register-then-invoke pair runs in microseconds rather than racing the
    /// inbound bucket's 5ms first-token refill.
    /// </summary>
    private static async Task WarmUpAsync(BackpressureHubFilter filter)
    {
        var warmContext = CreateInvocationContext("__warmup__");
        for (var i = 0; i < 3; i++)
        {
            await filter.InvokeMethodAsync(warmContext, _ => ValueTask.FromResult<object?>(null));
        }
    }

    private static void VerifyWarningCount(Mock<ILogger<BackpressureHubFilter>> logger, int expected)
        => logger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Exactly(expected));

    private static void VerifyInformationCount(Mock<ILogger<BackpressureHubFilter>> logger, int expected)
        => logger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Exactly(expected));

    private static HubInvocationContext CreateInvocationContext(
        string connectionId, string methodName = nameof(TestHub.Ping))
    {
        var method = typeof(TestHub).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance)!;
        return new HubInvocationContext(
            new FakeHubCallerContext(connectionId),
            new EmptyServiceProvider(),
            new TestHub(),
            method,
            Array.Empty<object?>());
    }

    private static HubLifetimeContext CreateLifetimeContext(string connectionId)
        => new(new FakeHubCallerContext(connectionId), new EmptyServiceProvider(), new TestHub());

    /// <summary>Concrete hub so <c>Hub.GetType().Name</c> is a stable, assertable value.</summary>
    private sealed class TestHub : Hub
    {
        public Task Ping() => Task.CompletedTask;
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    /// <summary>
    /// <see cref="HubCallerContext"/> is abstract and SignalR ships no test double, so
    /// this is the minimum surface the filter touches (ConnectionId only).
    /// </summary>
    private sealed class FakeHubCallerContext : HubCallerContext
    {
        public FakeHubCallerContext(string connectionId) => ConnectionId = connectionId;

        public override string ConnectionId { get; }
        public override string? UserIdentifier => null;
        public override ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}
