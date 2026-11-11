namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Result of a scraper run execution
/// </summary>
public class ScraperRunResult
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public bool Success { get; set; }
    public int ItemsAdded { get; set; }
    public int ItemsUpdated { get; set; }
    public int ItemsErrored { get; set; }
    public TimeSpan Duration { get; set; }
    public List<string> Errors { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}