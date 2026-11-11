namespace SailNexus.Services.Boats;

/// <summary>
/// URL-discovery surface for boat specification pages. Used by upstream
/// orchestration (intelligent + specification scraping) to find a starting
/// URL when the caller doesn't supply one, and to test whether an arbitrary
/// URL is scrapable.
///
/// Carved out of the former IBoatDataScrapingService god-interface as part
/// of T-0688's interface-segregation refactor — replaces the URL-discovery
/// methods that previously sat on the same interface as the scraping
/// orchestration methods.
/// </summary>
public interface IBoatUrlDiscoveryService
{
    /// <summary>
    /// Discover candidate specification URLs for a given make/model across
    /// sailboatdata.com, ybw.com, and known manufacturer domains.
    /// </summary>
    Task<List<string>> FindSpecificationUrlsAsync(
        string make,
        string model,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Heuristic test for whether a URL points at a page that contains
    /// scrapable boat specifications (by looking for spec keywords in the
    /// response body).
    /// </summary>
    Task<bool> CanScrapeUrlAsync(string url);
}
