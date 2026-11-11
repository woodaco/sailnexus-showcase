namespace SailNexus.DTOs.Scheduling;

/// <summary>
/// Strongly-typed DTOs for schedule statistics and metrics
/// </summary>

/// <summary>
/// Schedule statistics summary
/// </summary>
public class ScheduleStatisticsDto
{
    public int TotalJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int RecurringJobs { get; set; }
    public int OverdueJobs { get; set; }
}

/// <summary>
/// Performance metrics for scheduled jobs
/// </summary>
public class SchedulePerformanceMetricsDto
{
    public double OverallSuccessRate { get; set; }
    public double AverageExecutionTime { get; set; }
    public double TotalExecutions { get; set; }
    public double SuccessfulExecutions { get; set; }
    public double FailedExecutions { get; set; }
    public double AverageDuration { get; set; }
    public double MinDuration { get; set; }
    public double MaxDuration { get; set; }
    public double MedianDuration { get; set; }
    public double StandardDeviation { get; set; }
}

/// <summary>
/// System capacity information
/// </summary>
public class SystemCapacityDto
{
    public int TotalJobs { get; set; }
    public int RunningJobs { get; set; }
    public int PendingJobs { get; set; }
    public double CapacityUtilization { get; set; }
    public Dictionary<int, int> ScraperJobCounts { get; set; } = new();
    public int TotalScrapers { get; set; }
    public double AverageJobsPerScraper { get; set; }
}

/// <summary>
/// Maintenance metrics for the scheduler
/// </summary>
public class MaintenanceMetricsDto
{
    public int TotalJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedJobs { get; set; }
    public int FailedJobs { get; set; }
    public int TotalExecutions { get; set; }
    public double SuccessRate { get; set; }
    public double FailureRate { get; set; }
    public double AverageExecutionsPerJob { get; set; }
    public DateTime LastCalculated { get; set; }
}
