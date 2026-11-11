using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Scraper log retrieval. Carved from the Logs partial of the pre-split
/// PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperLogsManager
{
    Task<ScraperLogsResult> GetScraperLogsAsync(int scraperId, int limit = 50, string? level = null, DateTime? startTime = null, DateTime? endTime = null, CancellationToken cancellationToken = default);
}
