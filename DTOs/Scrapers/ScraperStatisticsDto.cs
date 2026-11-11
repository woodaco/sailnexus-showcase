namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Statistics for a scraper configuration
/// </summary>
public class ScraperStatisticsDto
{
    public int ScraperConfigurationId { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public int FailedRuns { get; set; }
    public int TotalItemsScraped { get; set; }
    public int TotalItemsAdded { get; set; }
    public int TotalItemsUpdated { get; set; }
    public ScraperDurationDto TotalRunTime { get; set; } = new();
    public ScraperDurationDto AverageRunTime { get; set; } = new();
    public double SuccessRate { get; set; }
    public double AverageRunTimeSeconds { get; set; }
    public DateTime? LastRunTime { get; set; }
    public List<DailyStatDto> DailyBreakdown { get; set; } = new();
}

/// <summary>
/// Daily statistics breakdown for scraper performance charts
/// </summary>
public class DailyStatDto
{
    public DateTime Date { get; set; }
    public int Runs { get; set; }
    public int ItemsScraped { get; set; }
    public int Errors { get; set; }
    public double SuccessRate { get; set; }
}