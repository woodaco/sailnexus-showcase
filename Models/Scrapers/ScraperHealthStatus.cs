namespace SailNexus.Models.Scrapers;

public class ScraperHealthStatus
{
    public int ScraperConfigurationId { get; set; }
    public string Status { get; set; } = "Unknown"; // Healthy, Warning, Error, Unknown
    public bool IsHealthy { get; set; }
    public string? LastError { get; set; }
    public DateTime? LastSuccessfulRun { get; set; }
    public DateTime? LastRun { get; set; }
    public int ConsecutiveFailures { get; set; }
    public TimeSpan? AverageResponseTime { get; set; }
    public double SuccessRate { get; set; }
    public List<string> Issues { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
    public DateTime LastChecked { get; set; } = DateTime.UtcNow;
}
