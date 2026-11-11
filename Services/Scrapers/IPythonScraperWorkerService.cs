namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for per-worker lifecycle (start, stop,
/// pause, resume, status, config). Split out of the old god
/// <c>IPythonScraperService</c> (T-0688 Wave D) so callers that only
/// need worker control (ScraperRunController, PythonHealthController,
/// ScraperDashboardController) no longer depend on the entire Python API
/// surface.
/// </summary>
public interface IPythonScraperWorkerService
{
    Task<List<Dictionary<string, object>>> GetPythonWorkersAsync(CancellationToken cancellationToken = default);
    Task<bool> StartPythonWorkerAsync(int scraperId, List<string> targetUrls, CancellationToken cancellationToken = default);
    Task<bool> StopPythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>?> GetPythonWorkerStatusAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<bool> PausePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<bool> ResumePythonWorkerAsync(int scraperId, CancellationToken cancellationToken = default);
    Task<bool> UpdatePythonWorkerConfigAsync(int scraperId, object request, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>?> GetPythonWorkerConfigAsync(int scraperId, CancellationToken cancellationToken = default);
}
