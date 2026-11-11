using System.Text.Json;

namespace SailNexus.Services.Llm.Observability;

/// <summary>
/// In-memory single source of truth for live LLM activity on the C# side.
///
/// <para>
/// <see cref="LlmActivityStreamConsumerService"/> writes to this state on
/// every stream event. <see cref="LlmActivityHub"/> reads from it on
/// connect to hydrate new clients, and <see cref="Controllers.Llm.LlmActivityController"/>
/// exposes it via REST for cold-start UI hydration.
/// </para>
/// </summary>
public interface ILlmActivityState
{
    /// <summary>
    /// Apply an envelope to the state. Idempotent on event id.
    /// Returns <c>true</c> when the event mutated state (vs. dedup'd).
    /// </summary>
    bool Apply(ActivityEventEnvelope envelope);

    /// <summary>
    /// Full live snapshot — every server's current state, in-flight set,
    /// recent event ring, aggregates. Used by the snapshot REST endpoint.
    /// </summary>
    LlmActivitySnapshot GetSnapshot();

    /// <summary>
    /// Lightweight topology used for hub-connect hydration: server list
    /// with names, models, and last-known load. No per-request detail.
    /// </summary>
    LlmActivityTopology GetTopologySnapshot();

    /// <summary>
    /// Per-server detail including its in-flight set and recent ring.
    /// </summary>
    LlmServerActivity? GetServer(int serverId);

    /// <summary>
    /// Events since <paramref name="sinceMonotonicNs"/>, oldest first.
    /// Used by the replay endpoint when a client reconnects.
    /// </summary>
    IReadOnlyList<ActivityEventEnvelope> Replay(long sinceMonotonicNs, int limit = 500);

    /// <summary>
    /// Set the static server registry (id → name + url + type). Called
    /// after every <c>LlmServer</c> config refresh so topology snapshots
    /// don't drift from the DB.
    /// </summary>
    void SetServerRegistry(IReadOnlyList<LlmServerDescriptor> servers);

    /// <summary>
    /// Pop in-flight requests that have lingered beyond
    /// <paramref name="ttl"/> without a terminal event. Returns the
    /// request ids that were synthetically failed. Called periodically
    /// by the consumer's housekeeping task.
    /// </summary>
    IReadOnlyList<string> SweepStaleInflight(TimeSpan ttl);

    /// <summary>
    /// Cheap in-memory introspection for the diagnostics endpoint. Returns
    /// internal cardinalities — no copies of the heavy collections.
    /// </summary>
    LlmActivityStateDiagnostics GetDiagnostics();
}

/// <summary>
/// Internal cardinalities snapshot for the diagnostics endpoint.
/// </summary>
public sealed record LlmActivityStateDiagnostics(
    int ServerSlotCount,
    int InflightCount,
    int RecentRingCount,
    int IdempotencyWindowCount,
    int CompletionLogCount,
    int TopologyCount);

public sealed record LlmServerDescriptor(
    int ServerId,
    string Name,
    string Url,
    string ServerType,
    string? LoadedModels);

/// <summary>
/// Aggregated counters that drive the global indicator + activity dashboard header.
/// </summary>
public sealed record LlmAggregates(
    int ActiveRequests,
    int QueueDepth,
    double TokensPerSecond,
    int RequestsLast60s,
    int FailuresLast60s,
    DateTime AsOfUtc);

public sealed record InflightRequest(
    string RequestId,
    int? ServerId,
    string? Caller,
    string? Op,
    string? Capability,
    string? Priority,
    string? Model,
    string? PromptPreview,
    DateTime QueuedAtUtc,
    DateTime? StartedAtUtc,
    DateTime? FirstTokenAtUtc,
    int OutputTokens,
    int ThinkingTokens,
    double LastTpsInst);

public sealed record LlmServerActivity(
    int ServerId,
    string Name,
    string? LoadedModels,
    string Health,
    int QueueDepth,
    int ActiveCount,
    double? CpuPct,
    double? MemPct,
    double? GpuPct,
    int? VramMb,
    bool CircuitOpen,
    IReadOnlyList<InflightRequest> Inflight,
    IReadOnlyList<ActivityEventEnvelope> Recent);

public sealed record LlmActivityTopology(
    IReadOnlyList<LlmServerDescriptor> Servers,
    LlmAggregates Aggregates,
    DateTime AsOfUtc);

public sealed record LlmActivitySnapshot(
    IReadOnlyList<LlmServerActivity> Servers,
    IReadOnlyList<InflightRequest> AllInflight,
    IReadOnlyList<ActivityEventEnvelope> RecentEvents,
    LlmAggregates Aggregates,
    DateTime AsOfUtc);
