namespace SailNexus.DTOs.Scrapers;

public class ScraperHealthStatusDto
{
    public int ScraperConfigurationId { get; set; }
    public string Status { get; set; } = "";
    public string? LastError { get; set; }
    public DateTime? LastSuccessfulRun { get; set; }
    public DateTime? LastRun { get; set; }
    public int ConsecutiveFailures { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}