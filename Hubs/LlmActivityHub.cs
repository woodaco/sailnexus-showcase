using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Services.Llm.Observability;
using System.Collections.Concurrent;

namespace SailNexus.Hubs;

/// <summary>
/// Dedicated SignalR hub for live LLM activity.
///
/// Carries per-request lifecycle events (queued/chosen/started/token-chunk/
/// completed/failed), per-server load + state changes, and circuit-breaker
/// transitions. Sourced from the <c>llm:activity</c> Redis stream by
/// <see cref="Services.Llm.Observability.LlmActivityStreamConsumerService"/>.
///
/// <para>
/// Three group families:
/// <list type="bullet">
///   <item><c>LlmAll</c> — every event, no filter. The activity dashboard route subscribes here.</item>
///   <item><c>LlmServer:{id}</c> — events scoped to one LlmServer.</item>
///   <item><c>LlmCaller:{name}</c> — events from one calling subsystem
///       (Enrichment.Description, LLMEngine.Score, Bosun.RAG, Fixture.Extract, …).</item>
/// </list>
/// </para>
///
/// <para>
/// Admin-only. The <see cref="AuthorizeAttribute"/> with the Admin policy
/// gates every connection — anonymous users never see LLM telemetry.
/// </para>
///
/// <para>
/// Subscriber tracking allows the consumer service to short-circuit
/// fan-out when nothing is listening; <see cref="HasAnySubscribers"/>
/// is the canonical "should we broadcast" flag.
/// </para>
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmActivityHub : Hub
{
    private static readonly ConcurrentDictionary<string, byte> _allSubscribers = new();
    private static readonly ConcurrentDictionary<string, byte> _serverSubscribers = new();
    private static readonly ConcurrentDictionary<string, byte> _callerSubscribers = new();

    private readonly ILogger<LlmActivityHub> _logger;
    private readonly ILlmActivityState _activityState;

    public LlmActivityHub(
        ILogger<LlmActivityHub> logger,
        ILlmActivityState activityState)
    {
        _logger = logger;
        _activityState = activityState;
    }

    /// <summary>
    /// True when at least one connection is subscribed to any group.
    /// The stream consumer reads this before each fan-out to skip
    /// broadcast work when no admin UI is watching.
    /// </summary>
    public static bool HasAnySubscribers =>
        !_allSubscribers.IsEmpty
        || !_serverSubscribers.IsEmpty
        || !_callerSubscribers.IsEmpty;

    public static int AllSubscriberCount => _allSubscribers.Count;
    public static int ServerSubscriberCount => _serverSubscribers.Count;
    public static int CallerSubscriberCount => _callerSubscribers.Count;

    // ── connection lifecycle ────────────────────────────────────────

    public override async Task OnConnectedAsync()
    {
        _logger.LogDebug(
            "LlmActivityHub: client {ConnectionId} connected",
            Context.ConnectionId);

        // Hydrate the new client with a topology snapshot so it can
        // render its layout before live events arrive. Sent privately
        // — non-subscribers don't get spammed.
        try
        {
            var topology = _activityState.GetTopologySnapshot();
            await Clients.Caller.SendAsync(
                SignalRMethods.LlmActivity.RoutingTopology,
                topology);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "topology snapshot send failed");
        }

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        var cid = Context.ConnectionId;
        _allSubscribers.TryRemove(cid, out _);
        // Server- and caller-specific group memberships are torn down
        // automatically by SignalR when the connection drops; the
        // dictionaries here track only the "in any of the LLM groups"
        // membership flag, so we eagerly clean it up.
        _serverSubscribers.TryRemove(cid, out _);
        _callerSubscribers.TryRemove(cid, out _);
        return base.OnDisconnectedAsync(exception);
    }

    // ── group subscriptions (client → hub) ──────────────────────────

    public async Task SubscribeAll()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "LlmAll");
        _allSubscribers[Context.ConnectionId] = 1;
        _logger.LogDebug(
            "LlmActivityHub: {ConnectionId} subscribed to LlmAll (n={N})",
            Context.ConnectionId, _allSubscribers.Count);
    }

    public async Task UnsubscribeAll()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "LlmAll");
        _allSubscribers.TryRemove(Context.ConnectionId, out _);
    }

    public async Task SubscribeServer(int serverId)
    {
        if (serverId <= 0)
            return;
        var group = $"LlmServer:{serverId}";
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        _serverSubscribers[Context.ConnectionId] = 1;
    }

    public async Task UnsubscribeServer(int serverId)
    {
        if (serverId <= 0)
            return;
        var group = $"LlmServer:{serverId}";
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, group);
        // Don't remove from _serverSubscribers — the client may still
        // be subscribed to other server groups. The dictionary's TTL
        // is the connection lifetime.
    }

    public async Task SubscribeCaller(string caller)
    {
        if (string.IsNullOrWhiteSpace(caller))
            return;
        // Sanitize — caller names are admin-controlled today but we
        // still pass through SignalR's group-name length cap.
        var safe = caller.Length > 80 ? caller[..80] : caller;
        await Groups.AddToGroupAsync(Context.ConnectionId, $"LlmCaller:{safe}");
        _callerSubscribers[Context.ConnectionId] = 1;
    }

    public async Task UnsubscribeCaller(string caller)
    {
        if (string.IsNullOrWhiteSpace(caller))
            return;
        var safe = caller.Length > 80 ? caller[..80] : caller;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"LlmCaller:{safe}");
    }
}
