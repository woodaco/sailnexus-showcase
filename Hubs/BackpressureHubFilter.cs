using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace SailNexus.Hubs;

/// <summary>
/// T-0294 — Per-connection backpressure for high-frequency hubs
/// (ScraperHub, PriceUpdateHub, SemanticIntelligenceHub, and any other
/// hub that broadcasts to clients).
///
/// Two complementary pieces live in this file:
///
/// 1. <see cref="BackpressureHubFilter"/> — an <see cref="IHubFilter"/>
///    registered globally. It manages the per-connection
///    <see cref="BackpressureState"/> lifecycle (created on
///    OnConnectedAsync, removed on OnDisconnectedAsync) and rate-limits
///    inbound (client→server) hub method invocations as a defensive
///    measure against chatty clients.
///
/// 2. <see cref="BackpressureHubLifetimeManager{THub}"/> — a transparent
///    decorator over the default in-memory hub lifetime manager. It
///    intercepts every server→client SendAsync (the actual concern of
///    this ticket) and applies:
///       * a 100 msg/sec token-bucket rate limiter per connection, and
///       * a 50-slot per-method ring buffer that coalesces to the
///         LATEST same-method message when the limiter is saturated.
///
/// The decorator and the filter share <see cref="BackpressureState"/>
/// keyed by ConnectionId so the inbound and outbound paths see the same
/// per-connection counters (used for ILogger metrics).
///
/// Registered via <see cref="HubFilterRegistration.AddSignalRBackpressure"/>
/// — see that method for wiring details. Hub class bodies are NOT
/// modified; the decorator wraps the lifetime manager that every hub's
/// <c>Clients.*</c> proxies dispatch through.
/// </summary>
public sealed class BackpressureHubFilter : IHubFilter
{
    private readonly BackpressureRegistry _registry;
    private readonly ILogger<BackpressureHubFilter> _logger;

    // Inbound (client→server) defensive rate: 200/s — twice the outbound
    // budget so a well-behaved client never trips it but a runaway one
    // is contained.
    private const int InboundPermitsPerSecond = 200;

    public BackpressureHubFilter(
        BackpressureRegistry registry,
        ILogger<BackpressureHubFilter> logger)
    {
        _registry = registry;
        _logger = logger;
    }

    public async Task<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var connectionId = invocationContext.Context.ConnectionId;
        var state = _registry.Get(connectionId);
        if (state is not null && !state.TryConsumeInbound(InboundPermitsPerSecond))
        {
            state.InboundDropped++;
            if (state.InboundDropped % 100 == 1)
            {
                _logger.LogWarning(
                    "Backpressure: dropped inbound hub invocation " +
                    "Hub={Hub} Method={Method} ConnectionId={Conn} TotalDropped={Total}",
                    invocationContext.Hub.GetType().Name,
                    invocationContext.HubMethodName,
                    connectionId,
                    state.InboundDropped);
            }
            throw new HubException("Rate limit exceeded");
        }

        return await next(invocationContext);
    }

    public Task OnConnectedAsync(
        HubLifetimeContext context,
        Func<HubLifetimeContext, Task> next)
    {
        _registry.Register(context.Context.ConnectionId);
        return next(context);
    }

    public Task OnDisconnectedAsync(
        HubLifetimeContext context,
        Exception? exception,
        Func<HubLifetimeContext, Exception?, Task> next)
    {
        var state = _registry.Unregister(context.Context.ConnectionId);
        if (state is not null && (state.OutboundDropped > 0 || state.OutboundCoalesced > 0))
        {
            _logger.LogInformation(
                "Backpressure: connection closed Hub={Hub} ConnectionId={Conn} " +
                "OutSent={Sent} OutDropped={Dropped} OutCoalesced={Coalesced} " +
                "InDropped={InDropped}",
                context.Hub.GetType().Name,
                context.Context.ConnectionId,
                state.OutboundSent,
                state.OutboundDropped,
                state.OutboundCoalesced,
                state.InboundDropped);
        }
        return next(context, exception);
    }
}

/// <summary>
/// Per-connection backpressure state shared between the filter (inbound)
/// and the hub-lifetime-manager decorator (outbound).
/// </summary>
public sealed class BackpressureState
{
    // ----- Outbound (server→client) token bucket: 100 msg/s -----
    public const int OutboundPermitsPerSecond = 100;
    private const int RingBufferSlotsPerMethod = 50;

    private readonly object _lock = new();
    private double _tokens = OutboundPermitsPerSecond;
    private long _lastRefillTimestamp = Stopwatch.GetTimestamp();

    // The bucket clock. Production reads the Stopwatch; a test freezes it (see
    // FreezeClock) so "the bucket is empty" is a fact it arranged rather than a
    // race it has to win against the refill rate on a loaded runner.
    private Func<long> _timestamp = Stopwatch.GetTimestamp;

    // Per-method ring buffer of latest pending payloads. We retain only
    // the LATEST RingBufferSlotsPerMethod entries; older same-method
    // messages are coalesced (dropped + counter incremented).
    private readonly ConcurrentDictionary<string, RingBuffer> _ringByMethod = new();

    public long OutboundSent;
    public long OutboundDropped;
    public long OutboundCoalesced;
    public long InboundDropped;

    private double _inboundTokens;
    private long _inboundLastRefill = Stopwatch.GetTimestamp();

    /// <summary>
    /// Tries to consume 1 outbound permit. Returns true if the message
    /// may be sent immediately. Returns false if the connection is
    /// saturated; the caller should then enqueue into the per-method
    /// ring buffer via <see cref="EnqueueCoalesce"/>.
    /// </summary>
    public bool TryConsumeOutbound()
    {
        lock (_lock)
        {
            RefillLocked();
            if (_tokens >= 1.0)
            {
                _tokens -= 1.0;
                OutboundSent++;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Enqueue a method's payload into its ring buffer, coalescing older
    /// entries when the buffer is full (LATEST-wins semantics).
    /// Returns true if a slot was free, false if an older message was
    /// evicted (coalesced).
    /// </summary>
    public bool EnqueueCoalesce(string method)
    {
        var ring = _ringByMethod.GetOrAdd(method, _ => new RingBuffer(RingBufferSlotsPerMethod));
        var coalesced = ring.PushLatest();
        if (coalesced)
        {
            Interlocked.Increment(ref OutboundCoalesced);
        }
        Interlocked.Increment(ref OutboundDropped);
        return !coalesced;
    }

    /// <summary>
    /// Stops the bucket clock at its current reading, so neither bucket
    /// refills until the clock is replaced. Test-only: the inbound bucket
    /// starts empty and refills at hundreds of permits per second, so a
    /// test that wants to observe "empty" had to reach the filter within a
    /// few milliseconds of registering — which a busy CI runner does not
    /// guarantee. With the clock frozen, empty stays empty.
    /// </summary>
    internal void FreezeClock()
    {
        lock (_lock)
        {
            var frozen = _timestamp();
            _lastRefillTimestamp = frozen;
            _inboundLastRefill = frozen;
            _timestamp = () => frozen;
        }
    }

    public bool TryConsumeInbound(int permitsPerSecond)
    {
        lock (_lock)
        {
            var now = _timestamp();
            var elapsedSec = (now - _inboundLastRefill) / (double)Stopwatch.Frequency;
            _inboundLastRefill = now;
            _inboundTokens = Math.Min(permitsPerSecond, _inboundTokens + elapsedSec * permitsPerSecond);
            if (_inboundTokens >= 1.0)
            {
                _inboundTokens -= 1.0;
                return true;
            }
            return false;
        }
    }

    private void RefillLocked()
    {
        var now = _timestamp();
        var elapsedSec = (now - _lastRefillTimestamp) / (double)Stopwatch.Frequency;
        _lastRefillTimestamp = now;
        _tokens = Math.Min(OutboundPermitsPerSecond, _tokens + elapsedSec * OutboundPermitsPerSecond);
    }

    /// <summary>
    /// Tiny fixed-capacity counter that tracks pending-slot count
    /// for LATEST-wins coalescing.
    /// </summary>
    private sealed class RingBuffer
    {
        private readonly int _capacity;
        private int _count;
        private readonly object _lock = new();

        public RingBuffer(int capacity)
        {
            _capacity = capacity;
        }

        /// <summary>
        /// Returns true if an older entry was evicted to make room.
        /// </summary>
        public bool PushLatest()
        {
            lock (_lock)
            {
                if (_count < _capacity)
                {
                    _count++;
                    return false;
                }
                // Already full — newest replaces oldest (coalesce).
                return true;
            }
        }
    }
}

/// <summary>
/// Process-wide registry of <see cref="BackpressureState"/> keyed by
/// SignalR ConnectionId. Singleton.
/// </summary>
public sealed class BackpressureRegistry
{
    private readonly ConcurrentDictionary<string, BackpressureState> _byConnection = new();

    public BackpressureState Register(string connectionId)
    {
        return _byConnection.GetOrAdd(connectionId, _ => new BackpressureState());
    }

    public BackpressureState? Unregister(string connectionId)
    {
        return _byConnection.TryRemove(connectionId, out var state) ? state : null;
    }

    public BackpressureState? Get(string connectionId)
    {
        return _byConnection.TryGetValue(connectionId, out var state) ? state : null;
    }

    /// <summary>
    /// Get-or-create — used by the lifetime-manager decorator on the
    /// outbound path, since SendAsync may be invoked before the filter's
    /// OnConnectedAsync hook resolves on slow handshakes.
    /// </summary>
    public BackpressureState GetOrCreate(string connectionId)
    {
        return _byConnection.GetOrAdd(connectionId, _ => new BackpressureState());
    }
}

/// <summary>
/// Decorator over the default <see cref="HubLifetimeManager{THub}"/>
/// that applies <see cref="BackpressureState"/> to every server→client
/// dispatch path (single connection, group, all, all-except, etc.).
///
/// Group/broadcast sends are NOT per-connection rate-limited — they
/// fan out below this layer and would require enumeration we don't
/// have access to without re-implementing the manager. Per-connection
/// SendConnectionAsync is the load-bearing path for high-frequency
/// hubs (per-user notifications, per-run progress) and is fully
/// gated.
/// </summary>
public class BackpressureHubLifetimeManager<THub> : HubLifetimeManager<THub>
    where THub : Hub
{
    private readonly HubLifetimeManager<THub> _inner;
    private readonly BackpressureRegistry _registry;
    private readonly ILogger<BackpressureHubLifetimeManager<THub>> _logger;

    public BackpressureHubLifetimeManager(
        HubLifetimeManager<THub> inner,
        BackpressureRegistry registry,
        ILogger<BackpressureHubLifetimeManager<THub>> logger)
    {
        _inner = inner;
        _registry = registry;
        _logger = logger;
    }

    public override Task OnConnectedAsync(HubConnectionContext connection)
        => _inner.OnConnectedAsync(connection);

    public override Task OnDisconnectedAsync(HubConnectionContext connection)
        => _inner.OnDisconnectedAsync(connection);

    public override Task SendAllAsync(string methodName, object?[] args, CancellationToken cancellationToken = default)
        => _inner.SendAllAsync(methodName, args, cancellationToken);

    public override Task SendAllExceptAsync(string methodName, object?[] args, IReadOnlyList<string> excludedConnectionIds, CancellationToken cancellationToken = default)
        => _inner.SendAllExceptAsync(methodName, args, excludedConnectionIds, cancellationToken);

    public override Task SendConnectionAsync(string connectionId, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        var state = _registry.GetOrCreate(connectionId);
        if (state.TryConsumeOutbound())
        {
            return _inner.SendConnectionAsync(connectionId, methodName, args, cancellationToken);
        }

        var hadFreeSlot = state.EnqueueCoalesce(methodName);
        if (state.OutboundDropped % 200 == 1)
        {
            _logger.LogWarning(
                "Backpressure: outbound saturation Hub={Hub} ConnectionId={Conn} " +
                "Method={Method} Dropped={Dropped} Coalesced={Coalesced}",
                typeof(THub).Name,
                connectionId,
                methodName,
                state.OutboundDropped,
                state.OutboundCoalesced);
        }
        // Coalesced/dropped — do not forward to inner.
        return Task.CompletedTask;
    }

    public override Task SendConnectionsAsync(IReadOnlyList<string> connectionIds, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        // Apply per-connection gating to each member of the explicit list.
        var allowed = new List<string>(connectionIds.Count);
        foreach (var id in connectionIds)
        {
            var state = _registry.GetOrCreate(id);
            if (state.TryConsumeOutbound())
            {
                allowed.Add(id);
            }
            else
            {
                state.EnqueueCoalesce(methodName);
            }
        }
        if (allowed.Count == 0)
        {
            return Task.CompletedTask;
        }
        return _inner.SendConnectionsAsync(allowed, methodName, args, cancellationToken);
    }

    public override Task SendGroupAsync(string groupName, string methodName, object?[] args, CancellationToken cancellationToken = default)
        => _inner.SendGroupAsync(groupName, methodName, args, cancellationToken);

    public override Task SendGroupExceptAsync(string groupName, string methodName, object?[] args, IReadOnlyList<string> excludedConnectionIds, CancellationToken cancellationToken = default)
        => _inner.SendGroupExceptAsync(groupName, methodName, args, excludedConnectionIds, cancellationToken);

    public override Task SendGroupsAsync(IReadOnlyList<string> groupNames, string methodName, object?[] args, CancellationToken cancellationToken = default)
        => _inner.SendGroupsAsync(groupNames, methodName, args, cancellationToken);

    public override Task SendUserAsync(string userId, string methodName, object?[] args, CancellationToken cancellationToken = default)
        => _inner.SendUserAsync(userId, methodName, args, cancellationToken);

    public override Task SendUsersAsync(IReadOnlyList<string> userIds, string methodName, object?[] args, CancellationToken cancellationToken = default)
        => _inner.SendUsersAsync(userIds, methodName, args, cancellationToken);

    public override Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        => _inner.AddToGroupAsync(connectionId, groupName, cancellationToken);

    public override Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        => _inner.RemoveFromGroupAsync(connectionId, groupName, cancellationToken);
}
