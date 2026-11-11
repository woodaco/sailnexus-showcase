namespace SailNexus.DTOs.Scrapers;

public class ExplorationResult
{
    public string WebsiteUrl { get; set; } = string.Empty;
    public bool IsScrapable { get; set; }
    public List<string> DiscoveredPatterns { get; set; } = new();
    public List<string> ListingUrls { get; set; } = new();
    public Dictionary<string, string> ExtractedFields { get; set; } = new();
    public List<string> Suggestions { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public DateTime ExploredAt { get; set; }
    public long ExplorationTimeMs { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}