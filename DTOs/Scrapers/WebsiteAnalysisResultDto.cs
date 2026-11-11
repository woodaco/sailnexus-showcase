namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Represents the result of a website analysis from the Python scraper service.
/// </summary>
public class WebsiteAnalysisResultDto
{
    public bool IsScrapable { get; set; }
    public List<string> Patterns { get; set; } = new();
    public List<string> ListingUrls { get; set; } = new();
    public Dictionary<string, string> ExtractedFields { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new(); // General metadata, not CrawlMetadataDto
    public string? ScraperUsed { get; set; }
    public string? ErrorMessage { get; set; }
}
