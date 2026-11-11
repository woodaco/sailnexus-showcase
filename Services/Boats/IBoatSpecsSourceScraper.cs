namespace SailNexus.Services.Boats;

/// <summary>
/// Narrow service for scraping boat specifications from known third-party
/// sources (sailboatdata.com, yachtsurvey.com, etc.) and for the intelligent-
/// discovery code path. Extracted from the former IBoatScrapingService god
/// interface in T-0688.
/// </summary>
public interface IBoatSpecsSourceScraper
{
    /// <summary>
    /// Scrape boat specifications from sailboatdata.com.
    /// </summary>
    Task<BoatSpecsScrapingResult> ScrapeFromSailboatDataAsync(string make, string model);

    /// <summary>
    /// Scrape boat specifications from yachtsurvey.com.
    /// </summary>
    Task<BoatSpecsScrapingResult> ScrapeFromYachtSurveyAsync(string make, string model);

    /// <summary>
    /// Scrape boat specifications from multiple sources and merge the results.
    /// </summary>
    Task<BoatSpecsScrapingResult> ScrapeFromMultipleSourcesAsync(string make, string model, List<string>? sources = null);

    /// <summary>
    /// Discover boat specifications via Python service intelligent-discovery.
    /// </summary>
    Task<BoatSpecsScrapingResult> IntelligentDiscoveryAsync(string make, string model, List<string>? additionalSearchTerms = null);
}
