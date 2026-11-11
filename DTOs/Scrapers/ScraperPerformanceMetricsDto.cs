namespace SailNexus.DTOs.Scrapers;

public class ScraperPerformanceMetricsDto
{
    public int ScraperConfigurationId { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public double SuccessRate { get; set; }
    public int TotalListings { get; set; }
    public int AverageListingsPerRun { get; set; }
    public TimeSpan AverageRunDuration { get; set; }
    public DateTime? LastSuccessfulRun { get; set; }
    public Dictionary<string, int> ErrorCounts { get; set; } = new();
}