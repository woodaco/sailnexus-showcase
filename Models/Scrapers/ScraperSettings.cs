namespace SailNexus.Models.Scrapers;

/// <summary>
/// Detailed scraper configuration settings for production use
/// </summary>
public class ScraperSettings
{
    /// <summary>
    /// Maximum number of concurrent requests
    /// </summary>
    public int MaxConcurrentRequests { get; set; } = 3;

    /// <summary>
    /// Maximum number of pages to scrape per run
    /// </summary>
    public int MaxPages { get; set; } = 50;

    /// <summary>
    /// Maximum number of images to download per listing
    /// </summary>
    public int MaxImagesPerListing { get; set; } = 20;

    public int RequestTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Delay between requests in milliseconds
    /// </summary>
    public int RequestDelayMs { get; set; } = 1000;

    /// <summary>
    /// Maximum retry attempts for failed requests
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Base backoff delay for retries in milliseconds
    /// </summary>
    public int RetryBackoffMs { get; set; } = 2000;

    /// <summary>
    /// Enable LLM-enhanced data extraction
    /// </summary>
    public bool EnableLLMExtraction { get; set; } = true;

    /// <summary>
    /// Enable image downloading
    /// </summary>
    public bool EnableImageDownload { get; set; } = true;

    /// <summary>
    /// Enable price change detection
    /// </summary>
    public bool EnablePriceTracking { get; set; } = true;

    /// <summary>
    /// User agent string for requests
    /// </summary>
    public string UserAgent { get; set; } = "SailNexus/1.0 (+https://sailboatdealfinder.com/bot)";

    public bool RespectRobotsTxt { get; set; } = true;

    /// <summary>
    /// Default country for listings without explicit location
    /// </summary>
    public string DefaultCountry { get; set; } = "USA";

    /// <summary>
    /// Circuit breaker failure threshold (failures before opening circuit)
    /// </summary>
    public int CircuitBreakerThreshold { get; set; } = 5;

    public int CircuitBreakerTimeoutMinutes { get; set; } = 10;

    /// <summary>
    /// Data quality validation settings
    /// </summary>
    public DataQualitySettings DataQuality { get; set; } = new();

    /// <summary>
    /// Source-specific CSS selectors and patterns
    /// </summary>
    public Dictionary<string, string> Selectors { get; set; } = new();

    /// <summary>
    /// Custom headers for requests
    /// </summary>
    public Dictionary<string, string> CustomHeaders { get; set; } = new();
}

/// <summary>
/// Data quality validation configuration
/// </summary>
public class DataQualitySettings
{
    /// <summary>
    /// Minimum price to be considered valid (in USD)
    /// </summary>
    public decimal MinPrice { get; set; } = 1000;

    /// <summary>
    /// Maximum price to be considered valid (in USD)
    /// </summary>
    public decimal MaxPrice { get; set; } = 10000000;

    /// <summary>
    /// Minimum length in feet
    /// </summary>
    public decimal MinLength { get; set; } = 10;

    /// <summary>
    /// Maximum length in feet
    /// </summary>
    public decimal MaxLength { get; set; } = 200;

    /// <summary>
    /// Minimum year to be considered valid
    /// </summary>
    public int MinYear { get; set; } = 1950;

    /// <summary>
    /// Maximum year to be considered valid
    /// </summary>
    public int MaxYear { get; set; } = DateTime.Now.Year + 2;

    /// <summary>
    /// Required fields that must be present
    /// </summary>
    public List<string> RequiredFields { get; set; } = new() { "Title", "Price", "Make", "Model" };

    /// <summary>
    /// Enable automatic data correction
    /// </summary>
    public bool EnableAutoCorrection { get; set; } = true;

    public bool EnableDuplicateDetection { get; set; } = true;
}

/// <summary>
/// Scraper health monitoring configuration
/// </summary>
public class ScraperHealthSettings
{
    /// <summary>
    /// Enable health monitoring
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Health check interval in minutes
    /// </summary>
    public int CheckIntervalMinutes { get; set; } = 15;

    /// <summary>
    /// Success rate threshold for healthy status (percentage)
    /// </summary>
    public double HealthySuccessRateThreshold { get; set; } = 80.0;

    /// <summary>
    /// Average response time threshold in milliseconds
    /// </summary>
    public int HealthyResponseTimeMs { get; set; } = 5000;

    /// <summary>
    /// Enable automatic recovery attempts
    /// </summary>
    public bool EnableAutoRecovery { get; set; } = true;

    /// <summary>
    /// Notification emails for health issues
    /// </summary>
    public List<string> NotificationEmails { get; set; } = new();
}

/// <summary>
/// Extension methods for scraper configuration
/// </summary>
public static class ScraperConfigurationExtensions
{
    /// <summary>
    /// Get strongly-typed scraper settings from the configuration
    /// </summary>
    public static ScraperSettings GetScraperSettings(this ScraperConfiguration config)
    {
        // Return default settings - individual properties are now directly accessible
        // via BrowserConfig, Config, DiscoveryConfig, DomainConfig, ExtractionConfig, BoatSpecsSchema
        return new ScraperSettings();
    }

    public static ScraperHealthSettings GetHealthSettings(this ScraperConfiguration config)
    {
        var settings = config.GetScraperSettings();
        return new ScraperHealthSettings(); // Could be extended to include health config in JSON
    }
}
