using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic.Sub;

/// <summary>
/// Operator-triggered + scheduled maintenance for the clustering subsystem:
/// keeps the Qdrant vector collection in sync with SQL (<see cref="ReconcileAsync"/>)
/// and re-embeds boat listings that have drifted (<see cref="ReindexAsync"/>).
/// Every call writes a <see cref="ClusterMaintenanceRun"/> audit row so the
/// admin Health page can show freshness + last-run history.
/// </summary>
public interface IClusterMaintenanceService
{
    /// <summary>
    /// Re-enqueue every active boat that is either never-indexed or whose
    /// <c>LastIndexedAt</c> is older than 24h. Each enqueue hands off to
    /// the existing <see cref="IBoatIndexingService"/> pipeline; this
    /// service does not block on the actual embed calls.
    /// </summary>
    Task<ClusterMaintenanceRun> ReconcileAsync(
        string triggeredByUserId,
        string? notes = null,
        CancellationToken ct = default);

    /// <summary>
    /// Force-re-embed every active boat (<c>scope="all"</c>) or only the
    /// stale/never-indexed ones (<c>scope="stale"</c>). Same enqueue path
    /// as <see cref="ReconcileAsync"/>; this variant just doesn't filter
    /// on the <c>LastIndexedAt</c> column when scope is "all".
    /// </summary>
    Task<ClusterMaintenanceRun> ReindexAsync(
        string scope,
        string triggeredByUserId,
        string? notes = null,
        CancellationToken ct = default);

    /// <summary>Audit history, newest first.</summary>
    Task<IReadOnlyList<ClusterMaintenanceRun>> ListRunsAsync(
        int limit = 25,
        CancellationToken ct = default);

    /// <summary>Most-recent finished reconcile, or null if there's never been one.</summary>
    Task<DateTime?> GetLastReconcileAtAsync(CancellationToken ct = default);
}
