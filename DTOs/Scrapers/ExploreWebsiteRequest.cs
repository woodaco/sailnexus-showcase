namespace SailNexus.DTOs.Scrapers;

public class ExploreWebsiteRequest
{
    public string WebsiteUrl { get; set; } = string.Empty;
    public int MaxPagesToExplore { get; set; } = 10;
    public bool AnalyzeListingStructure { get; set; } = true;
    public bool ExtractSampleData { get; set; } = true;
    public Dictionary<string, string> AdditionalHeaders { get; set; } = new();
    public int TimeoutSeconds { get; set; } = 30;
}