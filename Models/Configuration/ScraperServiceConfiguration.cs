namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration settings for the Python scraper service.
/// These settings control how the scraper operates, including performance tuning,
/// request handling, proxy configuration, and behavioral settings.
/// Settings are stored in the database and can be configured from the admin dashboard.
/// </summary>
public class ScraperServiceConfiguration
{
    /// <summary>
    /// Primary key identifier for the configuration record.
    /// </summary>
    public int Id { get; set; }

    #region Service Connection Settings

    /// <summary>
    /// The base URL for the Python scraper service.
    /// Used for all API requests to the scraper microservice.
    /// Example: "http://python-scraper:8001"
    /// </summary>
    public string PythonServiceUrl { get; set; } = "http://python-scraper:8001";

    /// <summary>
    /// The port number on which the Python scraper service listens.
    /// Should match the port in PythonServiceUrl.
    /// </summary>
    public int PythonServicePort { get; set; } = 8001;

    #endregion

    #region Request Handling Settings

    /// <summary>
    /// Delay in milliseconds between consecutive HTTP requests.
    /// Helps avoid rate limiting and reduces server load on target websites.
    /// Higher values are more polite but slower; lower values risk being blocked.
    /// </summary>
    public int DelayBetweenRequests { get; set; } = 2000;

    /// <summary>
    /// Request timeout in milliseconds for individual HTTP requests.
    /// Requests exceeding this timeout will be aborted and may be retried.
    /// Increase for slow-loading pages with heavy JavaScript.
    /// </summary>
    public int RequestTimeout { get; set; } = 45000;

    /// <summary>
    /// Number of retry attempts for failed requests before giving up.
    /// Applies to transient failures like network errors or timeouts.
    /// Set to 0 to disable retries.
    /// </summary>
    public int RetryAttempts { get; set; } = 3;

    #endregion

    #region Scraping Limits

    /// <summary>
    /// Maximum number of pages to process per scraper run.
    /// Limits resource usage and prevents runaway scraping sessions.
    /// Set based on typical listing count and available resources.
    /// </summary>
    public int MaxPagesPerScraper { get; set; } = 50;

    /// <summary>
    /// Maximum depth for crawling links from the initial page.
    /// Depth 1 = initial page only; Depth 2 = initial + linked pages; etc.
    /// Higher values discover more content but increase scraping time.
    /// </summary>
    public int MaxDepth { get; set; } = 3;

    /// <summary>
    /// Maximum number of individual boat listings to process per run.
    /// Prevents processing excessive listings in a single session.
    /// Useful for large marketplaces with thousands of listings.
    /// </summary>
    public int MaxListingsToProcess { get; set; } = 200;

    #endregion

    #region Content Filtering Thresholds

    /// <summary>
    /// Minimum score threshold (0.0-1.0) for extracted data quality.
    /// Content below this score is discarded as low-quality or irrelevant.
    /// Higher values produce cleaner data but may miss valid listings.
    /// </summary>
    public float ScoreThreshold { get; set; } = 0.3f;

    /// <summary>
    /// Minimum relevance threshold (0.0-1.0) for semantic matching.
    /// Used to filter listings that don't match sailboat criteria.
    /// Higher values reduce false positives but may exclude edge cases.
    /// </summary>
    public float RelevanceThreshold { get; set; } = 0.4f;

    #endregion

    #region Browser Behavior Settings

    /// <summary>
    /// Whether to simulate human-like browsing behavior.
    /// Includes random delays, mouse movements, and scrolling patterns.
    /// Highly recommended to avoid bot detection on most sites.
    /// </summary>
    public bool SimulateUser { get; set; } = true;

    /// <summary>
    /// Whether to run the browser in headless mode (no visible window).
    /// Headless is faster and uses less resources but may be detected.
    /// Set to false for debugging or sites that block headless browsers.
    /// </summary>
    public bool Headless { get; set; } = true;

    /// <summary>
    /// Whether to respect robots.txt directives from target websites.
    /// When true, the scraper will skip pages disallowed by robots.txt.
    /// Note: This is an ethical consideration; legal requirements vary by jurisdiction.
    /// </summary>
    public bool RespectRobotsTxt { get; set; } = false;

    /// <summary>
    /// Whether to persist browser sessions between scraper runs.
    /// Maintains cookies, localStorage, and session data across runs.
    /// Useful for sites requiring login or tracking visit history.
    /// </summary>
    public bool EnableSessionPersistence { get; set; } = true;

    /// <summary>
    /// User-Agent string sent with HTTP requests.
    /// Should mimic a common browser to avoid detection.
    /// Update periodically to match current browser versions.
    /// </summary>
    public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    #endregion

    #region Proxy Configuration

    /// <summary>
    /// Whether to route requests through proxy servers.
    /// Enables IP rotation to avoid rate limiting and blocks.
    /// Requires valid proxy provider credentials in environment variables.
    /// </summary>
    public bool EnableProxies { get; set; } = false;

    /// <summary>
    /// The proxy service provider name.
    /// Supported providers: "iproyal", "brightdata", "oxylabs", "smartproxy".
    /// Provider-specific configuration is handled automatically.
    /// </summary>
    public string ProxyProvider { get; set; } = "iproyal";

    /// <summary>
    /// The proxy endpoint address including port.
    /// Format varies by provider; typically "hostname:port".
    /// Credentials are appended automatically from environment variables.
    /// </summary>
    public string ProxyEndpoint { get; set; } = "rotating-residential.iproyal.com:32101";

    #endregion

    #region Stream Publishing

    /// <summary>
    /// Threshold in bytes above which the Python <c>RedisStreamPublisher</c>
    /// gzip-compresses the payload before adding it to a Redis stream.
    /// Default 32 KiB — large enough that most envelopes ship raw but small
    /// enough that the long-tail (e.g. full-page extractions) doesn't blow
    /// past the Redis 512 MiB string limit or saturate the network.
    /// Operator-tunable from the admin UI; lower it to compress more
    /// aggressively, raise it to skip compression for medium payloads.
    /// </summary>
    public int StreamCompressionThresholdBytes { get; set; } = 32_768;

    #endregion

    #region Audit Fields

    /// <summary>
    /// Timestamp when this configuration was first created.
    /// Automatically set on insert; should not be modified afterward.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp when this configuration was last modified.
    /// Should be updated whenever any setting is changed.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
