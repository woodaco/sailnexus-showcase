namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for Crawl4AI session lifecycle (create /
/// start / stop / destroy / status / list). Split out of the old god
/// <c>IPythonScraperService</c> (T-0688 Wave D) so callers that only need
/// session management (ScraperPythonController, ScraperAdminController,
/// ScheduleExecutionService, PythonScraperManager) no longer depend on
/// the entire Python API surface.
/// </summary>
public interface IPythonScraperCrawl4AiSessionService
{
    Task<List<Dictionary<string, object>>> GetActiveCrawl4AiSessionsAsync(CancellationToken cancellationToken = default);
    Task<bool> CreateCrawl4AiSessionAsync(string sessionId, object scraperConfig, CancellationToken cancellationToken = default);
    Task<bool> StartCrawl4AiScrapingAsync(string sessionId, List<string> targetUrls, CancellationToken cancellationToken = default);
    Task<bool> StartCrawl4AiJobAsync(int scraperId, object scraperConfig, List<string> targetUrls, CancellationToken cancellationToken = default);
    Task<bool> StopCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<bool> DestroyCrawl4AiSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>?> GetCrawl4AiSessionStatusAsync(string sessionId, CancellationToken cancellationToken = default);
}
