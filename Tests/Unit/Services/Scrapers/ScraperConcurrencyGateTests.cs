using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Scrapers;

/// <summary>
/// Tests for <see cref="ScraperConcurrencyGate"/>'s hand-rolled semaphore accounting
/// (_semaphoreAllocated / _semaphoreInUse / _swallowOnRelease). An off-by-one in the
/// shrink debit either leaks permits (the cap silently grows and the worker floods a
/// site) or starves the gate permanently (all scraping deadlocks), so every assertion
/// below pins an exact permit count rather than a "greater than zero".
///
/// No test sleeps: MinDelayBetweenScrapersSeconds is 0 everywhere except the dedicated
/// cancellation-rollback test, which uses a condition spin rather than a wall-clock wait.
/// </summary>
[Trait("Category", "Unit")]
public class ScraperConcurrencyGateTests
{
    /// <summary>
    /// Minimal hand-rolled <see cref="ISystemSettingsLiveStore"/> stub. Moq cannot raise
    /// an <c>event Action&lt;T&gt;</c> ergonomically, and the gate only needs Current + Changed.
    /// </summary>
    private sealed class StubLiveStore : ISystemSettingsLiveStore
    {
        public StubLiveStore(int maxConcurrent, int minDelaySeconds)
        {
            Current = new SystemSettings
            {
                MaxConcurrentScrapers = maxConcurrent,
                MinDelayBetweenScrapersSeconds = minDelaySeconds
            };
        }

        public SystemSettings Current { get; private set; }

        public event Action<SystemSettings>? Changed;

        public void Update(SystemSettings settings)
        {
            Current = settings;
            Changed?.Invoke(settings);
        }

        public void RaiseChanged(SystemSettings settings) => Changed?.Invoke(settings);

        public bool HasSubscribers => Changed != null;
    }

    private static ScraperConcurrencyGate CreateGate(StubLiveStore store) =>
        new(NullLogger<ScraperConcurrencyGate>.Instance, store);

    private static ScraperConcurrencyGate CreateGate(int maxConcurrent, int minDelaySeconds = 0) =>
        CreateGate(new StubLiveStore(maxConcurrent, minDelaySeconds));

    #region Construction

    [Fact]
    public void Constructor_SeedsPermitsFromLiveStoreSnapshot()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        Assert.Equal(2, gate.MaxPermits);
        Assert.Equal(2, gate.AvailablePermits);
        Assert.Equal(0, gate.InUseCount);
    }

    #endregion

    #region Acquire / release accounting

    [Fact]
    public async Task AcquireAsync_UpToTheCap_CompletesSynchronously_AndBeyondItBlocks()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        var leaseA = await gate.AcquireAsync("a");
        var leaseB = await gate.AcquireAsync("b");

        Assert.Equal(2, gate.InUseCount);
        Assert.Equal(0, gate.AvailablePermits);

        var pending = gate.AcquireAsync("c");
        Assert.False(pending.IsCompleted);

        leaseA.Dispose();

        var leaseC = await pending;
        Assert.Equal(2, gate.InUseCount);
        Assert.Equal(0, gate.AvailablePermits);

        leaseB.Dispose();
        leaseC.Dispose();
        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(2, gate.AvailablePermits);
    }

    [Fact]
    public async Task Lease_DisposedTwice_ReleasesExactlyOnePermit()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        var lease = await gate.AcquireAsync("a");
        Assert.Equal(1, gate.InUseCount);

        lease.Dispose();
        lease.Dispose();

        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(2, gate.AvailablePermits);

        // The counters above are derived from _maxPermits, so prove the SEMAPHORE itself
        // did not gain a third permit: exactly two acquires may complete synchronously.
        var first = gate.AcquireAsync("x");
        var second = gate.AcquireAsync("y");
        var third = gate.AcquireAsync("z");

        Assert.True(first.IsCompleted);
        Assert.True(second.IsCompleted);
        Assert.False(third.IsCompleted);

        (await first).Dispose();
        (await third).Dispose();
        (await second).Dispose();
    }

    #endregion

    #region Reconfigure — shrink, grow, clamp

    [Fact]
    public async Task Reconfigure_ShrinkWhileIdle_DrainsFreePermitsImmediately()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        gate.Reconfigure(1, 0);

        Assert.Equal(1, gate.MaxPermits);
        Assert.Equal(1, gate.AvailablePermits);
        Assert.Equal(0, gate.InUseCount);

        var first = gate.AcquireAsync("a");
        var second = gate.AcquireAsync("b");

        Assert.True(first.IsCompleted);
        Assert.False(second.IsCompleted);

        (await first).Dispose();
        (await second).Dispose();
    }

    [Fact]
    public async Task Reconfigure_ShrinkWhileBusy_SwallowsThePermitOnRelease()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        var leaseA = await gate.AcquireAsync("a");
        var leaseB = await gate.AcquireAsync("b");

        gate.Reconfigure(1, 0);

        // In-flight leases run to completion, so InUse legitimately exceeds the new cap.
        Assert.Equal(1, gate.MaxPermits);
        Assert.Equal(2, gate.InUseCount);
        Assert.Equal(0, gate.AvailablePermits); // clamped, never negative

        leaseA.Dispose(); // this release is swallowed by the shrink debit
        leaseB.Dispose(); // this one goes back to the semaphore

        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(1, gate.AvailablePermits);

        // The swallowed permit must NOT come back: only one acquire may complete now.
        var first = gate.AcquireAsync("x");
        var second = gate.AcquireAsync("y");

        Assert.True(first.IsCompleted);
        Assert.False(second.IsCompleted);

        (await first).Dispose();
        (await second).Dispose();
    }

    [Fact]
    public async Task Reconfigure_GrowAfterShrinkDebit_RestoresExactPermitCount()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        var leaseA = await gate.AcquireAsync("a");
        var leaseB = await gate.AcquireAsync("b");
        gate.Reconfigure(1, 0);
        leaseA.Dispose();
        leaseB.Dispose();

        gate.Reconfigure(3, 0);

        Assert.Equal(3, gate.MaxPermits);
        Assert.Equal(3, gate.AvailablePermits);

        var first = gate.AcquireAsync("x");
        var second = gate.AcquireAsync("y");
        var third = gate.AcquireAsync("z");
        var fourth = gate.AcquireAsync("w");

        Assert.True(first.IsCompleted);
        Assert.True(second.IsCompleted);
        Assert.True(third.IsCompleted);
        Assert.False(fourth.IsCompleted);

        (await first).Dispose();
        (await fourth).Dispose();
        (await second).Dispose();
        (await third).Dispose();
    }

    [Fact]
    public async Task Reconfigure_ShrinkThenGrowRepeatedly_KeepsPermitAccountingExact()
    {
        // Idempotency / conservation property: after N shrink-grow cycles the gate must
        // still hand out exactly MaxPermits leases and no more.
        using var gate = CreateGate(maxConcurrent: 4);

        for (var i = 0; i < 10; i++)
        {
            gate.Reconfigure(1, 0);
            gate.Reconfigure(4, 0);
        }

        Assert.Equal(4, gate.MaxPermits);
        Assert.Equal(4, gate.AvailablePermits);

        var leases = new List<IDisposable>();
        for (var i = 0; i < 4; i++)
        {
            var task = gate.AcquireAsync($"c{i}");
            Assert.True(task.IsCompleted, $"acquire {i} should have been granted immediately");
            leases.Add(await task);
        }

        var overflow = gate.AcquireAsync("overflow");
        Assert.False(overflow.IsCompleted);

        leases[0].Dispose();
        (await overflow).Dispose();
        for (var i = 1; i < leases.Count; i++)
        {
            leases[i].Dispose();
        }

        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(4, gate.AvailablePermits);
    }

    [Fact]
    public async Task Reconfigure_ClampsMaxConcurrentToOne_AndMinIntervalToZero()
    {
        using var gate = CreateGate(maxConcurrent: 3);

        gate.Reconfigure(0, -5);

        Assert.Equal(1, gate.MaxPermits);

        // minIntervalSeconds clamped to 0 -> the grant is not rate-limited.
        var task = gate.AcquireAsync("a");
        Assert.True(task.IsCompleted);
        (await task).Dispose();
    }

    [Fact]
    public void Reconfigure_ClampsMaxConcurrentToSemaphoreCeiling()
    {
        using var gate = CreateGate(maxConcurrent: 3);

        gate.Reconfigure(99999, 0);

        Assert.Equal(1024, gate.MaxPermits);
        Assert.Equal(1024, gate.AvailablePermits);
    }

    [Fact]
    public async Task Reconfigure_ToTheSameValues_IsIdempotent()
    {
        using var gate = CreateGate(maxConcurrent: 2);

        gate.Reconfigure(2, 0);
        gate.Reconfigure(2, 0);
        gate.Reconfigure(2, 0);

        Assert.Equal(2, gate.MaxPermits);
        Assert.Equal(2, gate.AvailablePermits);
        Assert.Equal(0, gate.InUseCount);

        // MaxPermits/AvailablePermits are both derived from _maxPermits, so on their own
        // they CANNOT see a no-op Reconfigure quietly Release()ing extra permits into the
        // semaphore (which would silently raise the real concurrency cap). Prove the
        // semaphore itself is still capped at 2: exactly two acquires complete
        // synchronously and the third must block.
        var first = gate.AcquireAsync("x");
        var second = gate.AcquireAsync("y");
        var third = gate.AcquireAsync("z");

        Assert.True(first.IsCompleted);
        Assert.True(second.IsCompleted);
        Assert.False(third.IsCompleted);

        (await first).Dispose();
        (await third).Dispose();
        (await second).Dispose();
    }

    #endregion

    #region Cancellation

    [Fact]
    public async Task AcquireAsync_PreCancelledToken_Throws_AndLeaksNoPermit()
    {
        using var gate = CreateGate(maxConcurrent: 2);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => gate.AcquireAsync("c", cts.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(ex);
        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(gate.MaxPermits, gate.AvailablePermits);

        // And the semaphore itself still holds all 2 permits.
        var first = gate.AcquireAsync("x");
        var second = gate.AcquireAsync("y");
        Assert.True(first.IsCompleted);
        Assert.True(second.IsCompleted);
        (await first).Dispose();
        (await second).Dispose();
    }

    [Fact]
    public async Task AcquireAsync_CancelledDuringRateLimitWait_RollsBackInUseAndPermit()
    {
        // MinDelay of 60s means the second acquire parks in Task.Delay; cancelling it must
        // take the rollback path (decrement _semaphoreInUse AND return the permit).
        using var gate = CreateGate(maxConcurrent: 2, minDelaySeconds: 60);
        using var cts = new CancellationTokenSource();

        var leaseA = await gate.AcquireAsync("a");
        Assert.Equal(1, gate.InUseCount);

        var pending = gate.AcquireAsync("b", cts.Token);

        // Condition spin (not a sleep): _semaphoreInUse is incremented inside the lock
        // BEFORE Task.Delay, so this proves we are parked in the rate-limit wait.
        Assert.True(SpinWait.SpinUntil(() => gate.InUseCount == 2, TimeSpan.FromSeconds(10)),
            "the second acquire never reached the rate-limit wait");

        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);

        Assert.Equal(1, gate.InUseCount);
        Assert.Equal(1, gate.AvailablePermits);

        leaseA.Dispose();
        Assert.Equal(0, gate.InUseCount);
        Assert.Equal(2, gate.AvailablePermits);
    }

    #endregion

    #region Live store integration

    [Fact]
    public void ChangedEvent_ReconfiguresGateWithoutAnExplicitReconfigureCall()
    {
        var store = new StubLiveStore(2, 0);
        using var gate = CreateGate(store);

        Assert.Equal(2, gate.MaxPermits);

        store.RaiseChanged(new SystemSettings
        {
            MaxConcurrentScrapers = 5,
            MinDelayBetweenScrapersSeconds = 0
        });

        Assert.Equal(5, gate.MaxPermits);
        Assert.Equal(5, gate.AvailablePermits);
    }

    [Fact]
    public void ChangedEvent_AppliesTheSettingsClampsToo()
    {
        var store = new StubLiveStore(2, 0);
        using var gate = CreateGate(store);

        store.RaiseChanged(new SystemSettings
        {
            MaxConcurrentScrapers = 0,
            MinDelayBetweenScrapersSeconds = -1
        });

        Assert.Equal(1, gate.MaxPermits);
    }

    [Fact]
    public void Dispose_UnsubscribesFromLiveStore_SoLaterChangesDoNotTouchTheSemaphore()
    {
        var store = new StubLiveStore(2, 0);
        var gate = CreateGate(store);

        Assert.True(store.HasSubscribers);

        gate.Dispose();

        Assert.False(store.HasSubscribers);

        // If the handler were still attached, ApplyConfiguration would call Release() on
        // the disposed SemaphoreSlim and throw ObjectDisposedException.
        var exception = Record.Exception(() => store.RaiseChanged(new SystemSettings
        {
            MaxConcurrentScrapers = 7,
            MinDelayBetweenScrapersSeconds = 0
        }));

        Assert.Null(exception);
    }

    #endregion
}
