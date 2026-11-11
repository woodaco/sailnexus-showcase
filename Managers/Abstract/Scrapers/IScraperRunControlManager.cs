using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Run control: cancel/force-cancel (single + bulk), running list, raw run
/// update, heartbeat, latest-run lookup. Carved from the Runs partial of
/// the pre-split PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperRunControlManager
{
    /// <summary>Sets status to Cancelling for graceful shutdown.</summary>
    Task<CancelRunResult> CancelScraperRunAsync(int runId, CancellationToken cancellationToken = default);

    /// <summary>Force cancel a stuck run without waiting for Python acknowledgment.</summary>
    Task<CancelRunResult> ForceCancelScraperRunAsync(int runId, CancellationToken cancellationToken = default);

    Task<BulkCancelResult> CancelAllScraperRunsAsync(CancellationToken cancellationToken = default);

    Task<BulkCancelResult> ForceCancelAllScraperRunsAsync(CancellationToken cancellationToken = default);

    Task<List<ScraperRun>> GetRunningRunsAsync(CancellationToken cancellationToken = default);

    Task<ScraperRun> UpdateScraperRunAsync(ScraperRun run, CancellationToken cancellationToken = default);

    Task UpdateHeartbeatAsync(int scraperId, DateTime timestamp, CancellationToken cancellationToken = default);

    Task<ScraperRun?> GetLatestRunForScraperAsync(int scraperId, CancellationToken cancellationToken = default);
}
