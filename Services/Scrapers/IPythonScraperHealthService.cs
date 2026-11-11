using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for health probing + active-run inspection.
/// Split out of the old god <c>IPythonScraperService</c> (T-0688 Wave D)
/// so health/monitoring callers (PythonHealthController, HealthCheckService,
/// ScraperHealthService, ServiceCommunicationTestController) no longer
/// depend on the entire Python API surface.
/// </summary>
public interface IPythonScraperHealthService
{
    Task<Dictionary<string, object>> GetServiceHealthAsync(CancellationToken cancellationToken = default);

    Task<List<Dictionary<string, object>>> GetActiveScrapingRunsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks the Python service to verify a scraper's target URL is reachable
    /// through the real scrape stack (adaptive direct HTTP → FlareSolverr → proxy).
    /// This replaces raw GET-against-TargetUrl health probes, which produced
    /// false 404s/403s for Cloudflare-fronted sites.
    /// </summary>
    Task<ScraperHealthCheckResult?> HealthCheckScraperAsync(
        int scraperId,
        string targetUrl,
        string? userAgent = null,
        int timeoutMs = 10_000,
        CancellationToken cancellationToken = default);
}
