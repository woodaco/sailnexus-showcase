namespace SailNexus.DTOs.Analytics;

public class ScraperAnalyticsDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public double ResponseTime { get; set; }
    public int Throughput { get; set; }
    public double ErrorRate { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public int TotalItemsScraped { get; set; }
    public DateTime? LastRun { get; set; }
    public DateTime? NextRun { get; set; }
}