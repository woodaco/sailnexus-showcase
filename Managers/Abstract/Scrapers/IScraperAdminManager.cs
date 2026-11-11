using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Operator/admin scraper-config level controls: start / stop / pause /
/// force-reset, plus admin worker status + heartbeat snapshots and audit
/// logging. Carved from the Admin + audit-log methods of the pre-split
/// PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperAdminManager
{
    Task<AdminStartScraperResult> StartScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>Cancels all runs and destroys sessions.</summary>
    Task<AdminStopScraperResult> StopScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default);

    Task<AdminPauseScraperResult> PauseScraperAdminAsync(int scraperId, CancellationToken cancellationToken = default);

    Task<ForceResetResult> ForceResetScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>Maps Crawl4AI sessions to WorkerStatus format.</summary>
    Task<List<AdminWorkerStatus>> GetAdminWorkersStatusAsync(CancellationToken cancellationToken = default);

    Task<List<ScraperHeartbeatStatus>> GetScraperHeartbeatsAsync(CancellationToken cancellationToken = default);

    Task LogAuditActionAsync(string action, string entityType, string entityId, string details, string? userId = null, string? userEmail = null, string? ipAddress = null, string? userAgent = null, CancellationToken cancellationToken = default);
}
