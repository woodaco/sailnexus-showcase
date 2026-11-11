namespace SailNexus.Services.Configuration;

/// <summary>
/// Synchronizes discovered LLM model lists into the
/// <c>LlmServerModelConfig</c> table. Shared by the auto-configurator and
/// the server-registration service so both pipelines converge on a single
/// upsert + stale-cleanup implementation guarded by one semaphore.
/// </summary>
public interface ILlmServerModelConfigSync
{
    /// <summary>
    /// Adds newly discovered models, re-enables previously-disabled ones,
    /// corrects mis-classified types (when the operator hasn't pinned them
    /// via <c>ListMode</c>), and disables models that vanished from the server.
    /// Thread-safe across concurrent callers via an internal semaphore.
    /// </summary>
    Task<LlmServerModelSyncResult> SyncAsync(
        IReadOnlyList<DiscoveredModel> discoveredModels,
        CancellationToken ct);
}

/// <summary>
/// Per-server sync counters surfaced by
/// <see cref="ILlmServerModelConfigSync.SyncAsync"/>.
/// </summary>
public sealed class LlmServerModelSyncResult
{
    public Dictionary<int, LlmServerModelSyncChanges> PerServer { get; } = new();
    public int TotalAdded => PerServer.Values.Sum(c => c.Added);
    public int TotalUpdated => PerServer.Values.Sum(c => c.Updated);
    public int TotalDisabled => PerServer.Values.Sum(c => c.Disabled);
    public int TotalChanged => TotalAdded + TotalUpdated + TotalDisabled;
}

public sealed class LlmServerModelSyncChanges
{
    public int ServerId { get; init; }
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Disabled { get; set; }
}

