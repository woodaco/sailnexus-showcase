namespace SailNexus.DTOs.Scrapers;

public class ScraperRunResultDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "";
    public bool Success { get; set; }
    public int ItemsAdded { get; set; }
    public int ItemsUpdated { get; set; }
    public int ItemsErrored { get; set; }
    public TimeSpan Duration { get; set; }
    public string? ErrorMessage { get; set; }
    public List<string> Errors { get; set; } = new();
}