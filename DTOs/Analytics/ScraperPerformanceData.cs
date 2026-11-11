namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Performance data for a specific scraper over a time period
/// </summary>
public class ScraperPerformanceData
{
    /// <summary>
    /// Hourly performance metrics for charts
    /// </summary>
    public List<HourlyMetric> HourlyMetrics { get; set; } = new();

    /// <summary>
    /// Daily performance metrics for weekly charts
    /// </summary>
    public List<DailyMetric> DailyMetrics { get; set; } = new();

    /// <summary>
    /// Summary statistics
    /// </summary>
    public PerformanceSummary Summary { get; set; } = new();
}

/// <summary>
/// Hourly aggregated performance metric for charts
/// </summary>
public class HourlyMetric
{
    /// <summary>
    /// Hour of day (0-23)
    /// </summary>
    public int Hour { get; set; }

    /// <summary>
    /// Total items scraped during this hour
    /// </summary>
    public int ItemsScraped { get; set; }

    /// <summary>
    /// Success rate as percentage (0-100)
    /// </summary>
    public double SuccessRate { get; set; }

    /// <summary>
    /// Average response time in seconds
    /// </summary>
    public double AvgResponseTime { get; set; }

    /// <summary>
    /// Error rate as percentage (0-100)
    /// </summary>
    public double ErrorRate { get; set; }

    /// <summary>
    /// Number of runs during this hour
    /// </summary>
    public int RunCount { get; set; }
}

/// <summary>
/// Daily aggregated performance metric for weekly charts
/// </summary>
public class DailyMetric
{
    /// <summary>
    /// Date for this metric
    /// </summary>
    public DateTime Date { get; set; }

    /// <summary>
    /// Total items scraped on this day
    /// </summary>
    public int ItemsScraped { get; set; }

    /// <summary>
    /// Average response time in seconds
    /// </summary>
    public double AvgResponseTime { get; set; }

    /// <summary>
    /// Success rate as percentage
    /// </summary>
    public double SuccessRate { get; set; }

    /// <summary>
    /// Number of runs on this day
    /// </summary>
    public int RunCount { get; set; }
}

/// <summary>
/// Summary statistics for a time period
/// </summary>
public class PerformanceSummary
{
    /// <summary>
    /// Total runs in the period
    /// </summary>
    public int TotalRuns { get; set; }

    public int SuccessfulRuns { get; set; }

    /// <summary>
    /// Total items scraped
    /// </summary>
    public int TotalItems { get; set; }

    /// <summary>
    /// Average items per run
    /// </summary>
    public double AvgItemsPerRun { get; set; }

    /// <summary>
    /// Peak items in a single run
    /// </summary>
    public int PeakItems { get; set; }

    /// <summary>
    /// Average response time in seconds
    /// </summary>
    public double AvgResponseTime { get; set; }
}
