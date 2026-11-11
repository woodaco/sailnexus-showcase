namespace SailNexus.DTOs.Scrapers;

public class ScraperConfigurationDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string TargetUrl { get; set; } = "";
    public bool IsActive { get; set; }
    public string? ScheduleCron { get; set; }
    public int IntervalMinutes { get; set; }
    public DateTime? LastRun { get; set; }
    public DateTime? NextRun { get; set; }
    public string Status { get; set; } = "";
    public string? LastError { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public int TotalItemsScraped { get; set; }
    // Strongly-typed Crawl4AI configuration
    public BrowserConfig? BrowserConfig { get; set; }
    public CrawlerRunConfig? Config { get; set; }
    public DiscoveryConfig? DiscoveryConfig { get; set; }
    public DomainConfig? DomainConfig { get; set; }
    public ExtractionConfig? ExtractionConfig { get; set; }

    public bool IntelligentScrapingEnabled { get; set; } = true;
    public string DataType { get; set; } = "intelligent_dual";
    public bool AutoCreateBoatModels { get; set; } = true;

    // Boat specifications scraping support
    public bool BoatSpecsEnabled { get; set; } = false;
    public string? SpecsTargetSites { get; set; }
    public BoatListingSchema? BoatSpecsSchema { get; set; }
    public string? BoatSpecsDataType { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
    public string? UpdatedBy { get; set; }
    public List<ScraperRunDto> ScraperRuns { get; set; } = new();
}