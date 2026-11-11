using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Read-only run / configuration lookup surface plus URL-to-DataType
/// detection. Used internally by
/// <see cref="IScraperStatusCallbackService"/> to resolve the scraper's
/// data-type before processing a completed crawl.
///
/// Narrow surface carved out of the old <c>IScraperCallbackManager</c>
/// god-interface (T-0688 Wave E).
/// </summary>
public interface IScraperRunQueryService
{
    Task<string> DetectDataTypeAsync(int scraperId, string url);

    Task<ScraperRun?> GetRunByIdWithConfigurationAsync(int runId);

    Task<ScraperRun?> GetRunByIdAsync(int runId);

    Task<ScraperConfiguration?> GetScraperConfigurationByIdAsync(int scraperId);
}
