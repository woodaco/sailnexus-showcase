namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request model for creating a new scraper configuration via Python service
/// </summary>
public class CreateScraperRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string TargetUrl { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string SearchUrlTemplate { get; set; } = "";
    public string ListingUrlPattern { get; set; } = "";
    public Dictionary<string, string> Selectors { get; set; } = new();
    public Dictionary<string, string> Headers { get; set; } = new();
    public List<string> UserAgents { get; set; } = new();
    public int DelayBetweenRequests { get; set; } = 2000;
    public int MaxRetries { get; set; } = 3;
    public bool EnableLLM { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string? ScheduleCron { get; set; }
    public int IntervalMinutes { get; set; } = 60;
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
}