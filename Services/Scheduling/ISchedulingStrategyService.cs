using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for selecting the next scheduled job to run based on the configured load balancing strategy.
/// No DbContext dependencies - receives all data as parameters and returns pure logic results.
/// Database operations are handled by ScheduleManager.
/// </summary>
public interface ISchedulingStrategyService
{
    ScheduledJob? GetNextJobToRun(
        LoadBalancingStrategy strategy,
        IEnumerable<ScheduledJob> pendingJobs,
        Dictionary<int, int> runningJobCounts,
        int? lastExecutedScraperId,
        int maxConcurrentScrapers,
        Dictionary<int, ScraperPerformanceStats>? scraperStats = null);
    int GetRunningScraperCount(IEnumerable<ScheduledJob> jobs);

    Dictionary<int, int> GetRunningJobCountsByScraper(IEnumerable<ScheduledJob> jobs);
    List<ScheduledJob> GetPendingJobsForScraper(IEnumerable<ScheduledJob> jobs, int scraperId);
    int GetPendingScraperJobCount(IEnumerable<ScheduledJob> jobs);

    /// <summary>
    /// Filters jobs to get only pending scraper jobs that are due for execution.
    /// </summary>
    IEnumerable<ScheduledJob> GetPendingScraperJobs(IEnumerable<ScheduledJob> jobs);

    int GetPriorityWeight(JobPriority priority);
}

/// <summary>
/// Performance statistics for a scraper, used in Performance-based strategy.
/// </summary>
public class ScraperPerformanceStats
{
    public int ScraperId { get; set; }
    public int TotalRuns { get; set; }
    public int SuccessfulRuns { get; set; }
    public double AverageItems { get; set; }

    public double SuccessRate => TotalRuns > 0 ? (double)SuccessfulRuns / TotalRuns : 1.0;
    public double Productivity => AverageItems / 100.0; // Normalized
}
