using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Read-only run / configuration lookup + URL-to-DataType detection.
///
/// Carved out of the old <c>ScraperCallbackManager.Cancellation</c>
/// partial (T-0688 Wave E). The DetectDataType path is the only consumer
/// of this service today (called from <see cref="IScraperStatusCallbackService.UpdateStatusAsync"/>);
/// the GetRun* / GetScraperConfiguration* lookups stay on the public
/// surface because they were on the pre-split god-interface — no
/// behavioral changes per CLAUDE.md.
/// </summary>
public sealed class ScraperRunQueryService : IScraperRunQueryService
{
    private readonly IScraperRunRepository _runRepo;
    private readonly IScraperConfigurationRepository _scraperRepo;
    private readonly ILogger<ScraperRunQueryService> _logger;

    public ScraperRunQueryService(
        IScraperRunRepository runRepo,
        IScraperConfigurationRepository scraperRepo,
        ILogger<ScraperRunQueryService> logger)
    {
        _runRepo = runRepo;
        _scraperRepo = scraperRepo;
        _logger = logger;
    }

    public async Task<string> DetectDataTypeAsync(int scraperId, string url)
    {
        try
        {
            var scraper = await _scraperRepo.GetByIdAsync(scraperId);
            if (scraper != null)
            {
                if (!string.IsNullOrEmpty(scraper.DataType))
                {
                    _logger.LogDebug("Data type from scraper config: {DataType}", scraper.DataType);
                    return scraper.DataType;
                }
            }

            // Fallback: detect from URL patterns
            if (url.Contains("boats") && (url.Contains("sailboatdata.com") || url.Contains("discovery")))
            {
                _logger.LogDebug("Data type detected from URL pattern as boat_discovery: {Url}", url);
                return "boat_discovery";
            }

            _logger.LogDebug("Data type defaulting to boat_listings for URL: {Url}", url);
            return "boat_listings";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error detecting data type for scraper {ScraperId}, defaulting to boat_listings", scraperId);
            return "boat_listings";
        }
    }

    public Task<ScraperRun?> GetRunByIdWithConfigurationAsync(int runId)
    {
        return _runRepo.GetByIdWithConfigurationAsync(runId);
    }

    public Task<ScraperRun?> GetRunByIdAsync(int runId)
    {
        return _runRepo.GetByIdAsync(runId);
    }

    public Task<ScraperConfiguration?> GetScraperConfigurationByIdAsync(int scraperId)
    {
        return _scraperRepo.GetByIdAsync(scraperId);
    }
}
