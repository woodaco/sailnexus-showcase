namespace SailNexus.Services.Boats;

/// <summary>
/// Direct boat-specification scraping surface — kicks off a Crawl4AI run
/// against a known specification URL (or discovers one from a make/model
/// pair via <see cref="IBoatUrlDiscoveryService"/>) and dispatches the
/// request to the Python scraper via the data-type-specific endpoint
/// (specifications / discovery / listings).
///
/// Carved out of the former IBoatDataScrapingService god-class /
/// god-interface as part of T-0688's interface-segregation refactor.
/// These three methods were public on the concrete class but never on
/// the interface — they were exercised only by unit tests, so the
/// segregation surface had to be widened to expose them.
/// </summary>
public interface IBoatSpecificationsScrapingService
{
    /// <summary>
    /// Scrape boat specifications for a specific make/model. If no
    /// <paramref name="sourceUrl"/> is supplied, discovers one via
    /// <see cref="IBoatUrlDiscoveryService.FindSpecificationUrlsAsync"/>.
    /// </summary>
    Task<bool> ScrapeBoatSpecificationsAsync(
        string make,
        string model,
        int runId,
        string? sourceUrl = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Scrape from a specific URL using the boat-specifications data type.
    /// </summary>
    Task<bool> ScrapeFromUrlAsync(
        string url,
        int runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Scrape from a specific URL with an explicit data type
    /// (boat_specifications / boat_discovery / boat_listing). Used by
    /// callers that have already classified the page type.
    /// </summary>
    Task<bool> ScrapeFromUrlAsync(
        string url,
        int runId,
        string dataType,
        CancellationToken cancellationToken = default);
}
