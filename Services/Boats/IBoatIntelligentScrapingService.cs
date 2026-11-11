namespace SailNexus.Services.Boats;

/// <summary>
/// High-level orchestration surface for boat scraping — dispatches to
/// the Python scraper with LLM-driven intelligent extraction strategies
/// for whole-page classification (model + listing in one pass), boat
/// model enrichment, or marketplace listing crawls.
///
/// Carved out of the former IBoatDataScrapingService god-interface as
/// part of T-0688's interface-segregation refactor — replaces the
/// orchestration methods (intelligent / model / listings / boat-alias)
/// that previously sat alongside the URL-discovery + specs-scraping
/// methods on a single interface.
/// </summary>
public interface IBoatIntelligentScrapingService
{
    /// <summary>
    /// Initiate intelligent boat scraping that can detect and process both boat models and listings.
    /// Uses AI to determine data type and extract accordingly.
    /// </summary>
    /// <param name="url">URL to scrape</param>
    /// <param name="runId">Run ID for tracking this scraping operation</param>
    /// <param name="expectedDataType">Expected data type: "boat_model", "boat_listing", "intelligent_dual"</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task<bool> ScrapeIntelligentAsync(
        string url,
        int runId,
        string expectedDataType = "intelligent_dual",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Initiate boat model scraping for a specific make/model.
    /// </summary>
    Task<bool> ScrapeBoatModelAsync(
        string make,
        string model,
        int runId,
        string? sourceUrl = null,
        int? enrichmentJobId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Initiate boat listing scraping from marketplace URLs.
    /// </summary>
    Task<bool> ScrapeBoatListingsAsync(
        string url,
        int runId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Scrape boat data for a specific make/model. Convenience alias that
    /// delegates to <see cref="ScrapeBoatModelAsync"/>; preserved for
    /// caller compatibility with the former god-interface.
    /// </summary>
    Task<bool> ScrapeBoatAsync(
        string make,
        string model,
        string? url,
        int runId,
        int? enrichmentJobId = null,
        CancellationToken cancellationToken = default);
}
