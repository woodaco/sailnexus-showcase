using Hangfire;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic.Sub;

namespace SailNexus.Jobs;

/// <summary>
/// Periodic Qdrant ↔ SQL drift reconciler. Re-enqueues stale / never-indexed
/// boats via the same path the admin Health page's "Reconcile" button uses,
/// so each run lands as an auditable <see cref="ClusterMaintenanceRun"/>
/// row tagged with TriggeredByUserId="system-drift-reconcile".
///
/// Complementary to the older <c>SemanticIndexReconcileJob</c>: that job
/// runs nightly to catch boats the live indexer missed, while this one
/// runs every 6h and additionally writes an audit row + updates the
/// <c>LastReconcileAt</c> badge on the Health page.
/// </summary>
[AutomaticRetry(Attempts = 0)]
[Queue("default")]
public class ClusterDriftReconcileJob
{
    private readonly IClusterMaintenanceService _maintenance;
    private readonly ILogger<ClusterDriftReconcileJob> _logger;

    public ClusterDriftReconcileJob(
        IClusterMaintenanceService maintenance,
        ILogger<ClusterDriftReconcileJob> logger)
    {
        _maintenance = maintenance;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var run = await _maintenance.ReconcileAsync(
            triggeredByUserId: "system-drift-reconcile",
            notes: "Scheduled 6-hourly drift reconcile",
            ct: CancellationToken.None);
        _logger.LogInformation(
            "ClusterDriftReconcile: run #{Id} status={Status} affected={Affected}/{Considered}",
            run.Id, run.Status, run.ItemsAffected, run.ItemsConsidered);
    }
}
