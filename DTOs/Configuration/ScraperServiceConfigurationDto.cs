namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for Python scraper service configuration settings.
/// </summary>
public class ScraperServiceConfigurationDto
{
    public int Id { get; set; }

    // Service Connection Settings
    public string PythonServiceUrl { get; set; } = "http://127.0.0.1:8001";
    public int PythonServicePort { get; set; } = 8001;

    // Request Handling Settings
    public int DelayBetweenRequests { get; set; } = 2000;
    public int RequestTimeout { get; set; } = 45000;
    public int RetryAttempts { get; set; } = 3;

    // Scraping Limits
    public int MaxPagesPerScraper { get; set; } = 50;
    public int MaxDepth { get; set; } = 3;
    public int MaxListingsToProcess { get; set; } = 200;

    // Content Filtering Thresholds
    public float ScoreThreshold { get; set; } = 0.3f;
    public float RelevanceThreshold { get; set; } = 0.4f;

    // Browser Behavior Settings
    public bool SimulateUser { get; set; } = true;
    public bool Headless { get; set; } = true;
    public bool RespectRobotsTxt { get; set; } = false;
    public bool EnableSessionPersistence { get; set; } = true;
    public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    // Proxy Configuration
    public bool EnableProxies { get; set; } = false;
    public string ProxyProvider { get; set; } = "iproyal";
    public string ProxyEndpoint { get; set; } = "rotating-residential.iproyal.com:32101";

    // Stream Publishing
    public int StreamCompressionThresholdBytes { get; set; } = 32_768;

    // Audit Fields
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for updating scraper service configuration.
/// </summary>
public class UpdateScraperServiceConfigurationRequest
{
    // Service Connection Settings
    public string? PythonServiceUrl { get; set; }
    public int? PythonServicePort { get; set; }

    // Request Handling Settings
    public int? DelayBetweenRequests { get; set; }
    public int? RequestTimeout { get; set; }
    public int? RetryAttempts { get; set; }

    // Scraping Limits
    public int? MaxPagesPerScraper { get; set; }
    public int? MaxDepth { get; set; }
    public int? MaxListingsToProcess { get; set; }

    // Content Filtering Thresholds
    public float? ScoreThreshold { get; set; }
    public float? RelevanceThreshold { get; set; }

    // Browser Behavior Settings
    public bool? SimulateUser { get; set; }
    public bool? Headless { get; set; }
    public bool? RespectRobotsTxt { get; set; }
    public bool? EnableSessionPersistence { get; set; }
    public string? UserAgent { get; set; }

    // Proxy Configuration
    public bool? EnableProxies { get; set; }
    public string? ProxyProvider { get; set; }
    public string? ProxyEndpoint { get; set; }

    // Stream Publishing
    public int? StreamCompressionThresholdBytes { get; set; }
}
