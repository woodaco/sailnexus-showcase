using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Narrow Python-scraper client for the three boat-specific scrape entry
/// points (discovery / listings / specifications). Split out of the old
/// god <c>IPythonScraperService</c> (T-0688 Wave D) so callers that only
/// dispatch boat scrapes (BoatSpecificationsScrapingService,
/// BoatIntelligentScrapingService, WatchedBoatRescrapeManager) no longer
/// depend on the entire Python API surface.
/// </summary>
public interface IPythonScraperBoatScrapingService
{
    Task<bool> ScrapeBoatDiscoveryAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> ScrapeBoatListingsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> ScrapeBoatSpecificationsAsync(ScrapingRequestDto request, CancellationToken cancellationToken = default);
}
