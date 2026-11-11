namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for scraping behavior, page timeouts, and delays.
/// All scraping timing should be defined here, not hardcoded.
/// </summary>
public class ScrapingBehaviorConfiguration
{
    public int Id { get; set; }

    #region Page Timeouts

    /// <summary>
    /// Default page load timeout in milliseconds.
    /// Default: 60000ms (60 seconds).
    /// </summary>
    public int DefaultPageTimeoutMs { get; set; } = 60000;

    /// <summary>
    /// Page timeout for boat data scraping in milliseconds.
    /// Default: 90000ms (90 seconds).
    /// </summary>
    public int BoatDataPageTimeoutMs { get; set; } = 90000;

    /// <summary>
    /// Page timeout for discovery operations in milliseconds.
    /// Default: 60000ms (60 seconds).
    /// </summary>
    public int DiscoveryPageTimeoutMs { get; set; } = 60000;

    /// <summary>
    /// Page timeout for listing scraping in milliseconds.
    /// Default: 45000ms (45 seconds).
    /// </summary>
    public int ListingPageTimeoutMs { get; set; } = 45000;

    /// <summary>
    /// Short page timeout for quick checks in milliseconds.
    /// Default: 30000ms (30 seconds).
    /// </summary>
    public int ShortPageTimeoutMs { get; set; } = 30000;

    #endregion

    #region Request Delays

    /// <summary>
    /// Minimum delay between requests in milliseconds.
    /// Default: 1000ms (1 second).
    /// </summary>
    public int MinRequestDelayMs { get; set; } = 1000;

    /// <summary>
    /// Maximum delay between requests in milliseconds.
    /// Default: 3000ms (3 seconds).
    /// </summary>
    public int MaxRequestDelayMs { get; set; } = 3000;

    /// <summary>
    /// Delay between pages during listing scraping in milliseconds.
    /// Default: 2000ms (2 seconds).
    /// </summary>
    public int PageNavigationDelayMs { get; set; } = 2000;

    /// <summary>
    /// Short delay for quick operations in milliseconds.
    /// Default: 500ms.
    /// </summary>
    public int ShortDelayMs { get; set; } = 500;

    /// <summary>
    /// Discovery operation rate limiting delay in milliseconds.
    /// Default: 1500ms (1.5 seconds).
    /// </summary>
    public int DiscoveryDelayMs { get; set; } = 1500;

    #endregion

    #region Template Generation

    /// <summary>
    /// Maximum pages to scrape per template.
    /// Default: 50 pages.
    /// </summary>
    public int TemplateMaxPages { get; set; } = 50;

    /// <summary>
    /// Minimum delay between pages during template generation in milliseconds.
    /// Default: 3000ms (3 seconds).
    /// </summary>
    public int TemplateMinDelayMs { get; set; } = 3000;

    /// <summary>
    /// Maximum delay between pages during template generation in milliseconds.
    /// Default: 6000ms (6 seconds).
    /// </summary>
    public int TemplateMaxDelayMs { get; set; } = 6000;

    /// <summary>
    /// Pages between session rotations during template generation.
    /// Default: 25 pages.
    /// </summary>
    public int SessionRotationInterval { get; set; } = 25;

    #endregion

    #region Performance Defaults

    /// <summary>
    /// Default requests per minute for performance tracking.
    /// Default: 30 requests.
    /// </summary>
    public int DefaultRequestsPerMinute { get; set; } = 30;

    /// <summary>
    /// Default items processed per minute for performance tracking.
    /// Default: 30 items.
    /// </summary>
    public int DefaultItemsPerMinute { get; set; } = 30;

    /// <summary>
    /// Default average scrape time in seconds for profile estimation.
    /// Default: 30 seconds.
    /// </summary>
    public int DefaultScrapeTimeSeconds { get; set; } = 30;

    #endregion

    #region Data Validation

    /// <summary>
    /// Minimum valid year for boat data.
    /// Default: 1950.
    /// </summary>
    public int MinValidYear { get; set; } = 1950;

    /// <summary>
    /// Maximum valid boat length in feet.
    /// Default: 200 feet.
    /// </summary>
    public int MaxValidLength { get; set; } = 200;

    /// <summary>
    /// Minimum required missing fields before flagging quality.
    /// Default: 5 fields.
    /// </summary>
    public int QualityFlagMissingFieldCount { get; set; } = 5;

    /// <summary>
    /// Minimum quality score before flagging.
    /// Default: 70.
    /// </summary>
    public int QualityFlagMinScore { get; set; } = 70;

    #endregion

    #region Image Handling

    /// <summary>
    /// Maximum concurrent image downloads.
    /// Default: 5 downloads.
    /// </summary>
    public int MaxConcurrentImageDownloads { get; set; } = 5;

    /// <summary>
    /// Maximum image file size in bytes.
    /// Default: 10485760 bytes (10 MB).
    /// </summary>
    public long MaxImageSizeBytes { get; set; } = 10485760;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
