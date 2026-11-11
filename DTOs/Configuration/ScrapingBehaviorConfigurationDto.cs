namespace SailNexus.DTOs.Configuration;

public class ScrapingBehaviorConfigurationDto
{
    public int Id { get; set; }

    // Page Timeouts
    public int DefaultPageTimeoutMs { get; set; } = 60000;
    public int BoatDataPageTimeoutMs { get; set; } = 90000;
    public int DiscoveryPageTimeoutMs { get; set; } = 60000;
    public int ListingPageTimeoutMs { get; set; } = 45000;
    public int ShortPageTimeoutMs { get; set; } = 30000;

    // Request Delays
    public int MinRequestDelayMs { get; set; } = 1000;
    public int MaxRequestDelayMs { get; set; } = 3000;
    public int PageNavigationDelayMs { get; set; } = 2000;
    public int ShortDelayMs { get; set; } = 500;
    public int DiscoveryDelayMs { get; set; } = 1500;

    // Template Generation
    public int TemplateMaxPages { get; set; } = 50;
    public int TemplateMinDelayMs { get; set; } = 3000;
    public int TemplateMaxDelayMs { get; set; } = 6000;
    public int SessionRotationInterval { get; set; } = 25;

    // Performance Defaults
    public int DefaultRequestsPerMinute { get; set; } = 30;
    public int DefaultItemsPerMinute { get; set; } = 30;
    public int DefaultScrapeTimeSeconds { get; set; } = 30;

    // Data Validation
    public int MinValidYear { get; set; } = 1950;
    public int MaxValidLength { get; set; } = 200;
    public int QualityFlagMissingFieldCount { get; set; } = 5;
    public int QualityFlagMinScore { get; set; } = 70;

    // Image Handling
    public int MaxConcurrentImageDownloads { get; set; } = 5;
    public long MaxImageSizeBytes { get; set; } = 10485760;

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Partial update request — only non-null fields are applied. Mirrors the
/// pattern used by UpdateAntiBotConfigurationRequest /
/// UpdateScraperServiceConfigurationRequest.
/// </summary>
public class UpdateScrapingBehaviorConfigurationRequest
{
    // Page Timeouts
    public int? DefaultPageTimeoutMs { get; set; }
    public int? BoatDataPageTimeoutMs { get; set; }
    public int? DiscoveryPageTimeoutMs { get; set; }
    public int? ListingPageTimeoutMs { get; set; }
    public int? ShortPageTimeoutMs { get; set; }

    // Request Delays
    public int? MinRequestDelayMs { get; set; }
    public int? MaxRequestDelayMs { get; set; }
    public int? PageNavigationDelayMs { get; set; }
    public int? ShortDelayMs { get; set; }
    public int? DiscoveryDelayMs { get; set; }

    // Template Generation
    public int? TemplateMaxPages { get; set; }
    public int? TemplateMinDelayMs { get; set; }
    public int? TemplateMaxDelayMs { get; set; }
    public int? SessionRotationInterval { get; set; }

    // Performance Defaults
    public int? DefaultRequestsPerMinute { get; set; }
    public int? DefaultItemsPerMinute { get; set; }
    public int? DefaultScrapeTimeSeconds { get; set; }

    // Data Validation
    public int? MinValidYear { get; set; }
    public int? MaxValidLength { get; set; }
    public int? QualityFlagMissingFieldCount { get; set; }
    public int? QualityFlagMinScore { get; set; }

    // Image Handling
    public int? MaxConcurrentImageDownloads { get; set; }
    public long? MaxImageSizeBytes { get; set; }
}
