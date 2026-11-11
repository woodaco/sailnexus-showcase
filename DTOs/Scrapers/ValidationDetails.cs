namespace SailNexus.DTOs.Scrapers;

public class ValidationDetails
{
    public int ResponseTimeMs { get; set; }
    public int PagesScraped { get; set; }
    public int ListingsFound { get; set; }
    public int ValidListings { get; set; }
    public List<SampleListing> SampleData { get; set; } = new();
    public RobotsStatus RobotsStatus { get; set; } = new();
    public ConfigurationStatus ConfigurationStatus { get; set; } = new();
}