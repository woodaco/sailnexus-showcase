namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for cross-worker admin operations
/// (bulk action, summary/perf metrics, pause/resume/stop-all, website
/// exploration). Split out of the old god <c>IPythonScraperService</c>
/// (T-0688 Wave D) so admin/dashboard callers (ScraperManagementController)
/// no longer depend on per-worker lifecycle or extraction APIs.
/// </summary>
public interface IPythonScraperWorkerAdminService
{
    Task<Dictionary<string, object>> BulkPythonWorkerActionAsync(object request, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> GetPythonWorkerPerformanceMetricsAsync(int? scraperId, int hours, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> GetPythonWorkersSummaryAsync(CancellationToken cancellationToken = default);
    Task<bool> PauseAllPythonWorkersAsync(CancellationToken cancellationToken = default);
    Task<bool> ResumeAllPythonWorkersAsync(CancellationToken cancellationToken = default);
    Task<bool> StopAllPythonWorkersAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> ExploreWebsiteAsync(string url, int maxPages, bool analyzeStructure, bool extractSample, int timeout, CancellationToken cancellationToken = default);
}
