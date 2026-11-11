using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure implementation of scheduling strategy service that selects jobs based on configured load balancing strategy.
/// No DbContext dependencies - all data is passed as parameters.
/// </summary>
public class SchedulingStrategyService : ISchedulingStrategyService
{
    private readonly ILogger<SchedulingStrategyService> _logger;

    public SchedulingStrategyService(ILogger<SchedulingStrategyService> logger)
    {
        _logger = logger;
    }

    public ScheduledJob? GetNextJobToRun(
        LoadBalancingStrategy strategy,
        IEnumerable<ScheduledJob> pendingJobs,
        Dictionary<int, int> runningJobCounts,
        int? lastExecutedScraperId,
        int maxConcurrentScrapers,
        Dictionary<int, ScraperPerformanceStats>? scraperStats = null)
    {
        _logger.LogDebug("Getting next job using strategy: {Strategy}", strategy);

        var pendingList = GetPendingScraperJobs(pendingJobs).ToList();

        if (pendingList.Count == 0)
            return null;

        return strategy switch
        {
            LoadBalancingStrategy.RoundRobin => GetNextRoundRobinJob(pendingList, lastExecutedScraperId),
            LoadBalancingStrategy.WeightedRoundRobin => GetNextWeightedRoundRobinJob(pendingList),
            LoadBalancingStrategy.LeastConnections => GetNextLeastConnectionsJob(pendingList, runningJobCounts),
            LoadBalancingStrategy.ResourceBased => GetNextResourceBasedJob(pendingList, runningJobCounts, maxConcurrentScrapers),
            LoadBalancingStrategy.Performance => GetNextPerformanceBasedJob(pendingList, scraperStats),
            _ => GetNextDefaultJob(pendingList)
        };
    }

    /// <summary>
    /// Round-robin: Rotate through scrapers in order, giving each scraper a turn before repeating.
    /// </summary>
    private ScheduledJob? GetNextRoundRobinJob(List<ScheduledJob> pendingJobs, int? lastExecutedScraperId)
    {
        // Get distinct scraper IDs with pending jobs, ordered
        var scraperIds = pendingJobs
            .Where(j => j.ScraperConfigurationId.HasValue)
            .Select(j => j.ScraperConfigurationId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        if (scraperIds.Count == 0)
            return pendingJobs.FirstOrDefault();

        int nextScraperIndex = 0;
        if (lastExecutedScraperId.HasValue)
        {
            var currentIndex = scraperIds.IndexOf(lastExecutedScraperId.Value);
            nextScraperIndex = (currentIndex + 1) % scraperIds.Count;
        }

        var nextScraperId = scraperIds[nextScraperIndex];

        _logger.LogDebug("Round-robin selecting scraper {ScraperId} (last was {LastScraperId})",
            nextScraperId, lastExecutedScraperId);

        return pendingJobs
            .Where(j => j.ScraperConfigurationId == nextScraperId)
            .OrderBy(j => j.Priority)
            .ThenBy(j => j.ScheduledTime)
            .FirstOrDefault();
    }

    /// <summary>
    /// Weighted round-robin: Scrapers with higher priority jobs get more turns.
    /// Jobs with higher priority (lower enum value = higher priority) are weighted more heavily.
    /// </summary>
    private ScheduledJob? GetNextWeightedRoundRobinJob(List<ScheduledJob> pendingJobs)
    {
        var scraperWeights = pendingJobs
            .Where(j => j.ScraperConfigurationId.HasValue)
            .GroupBy(j => j.ScraperConfigurationId!.Value)
            .Select(g => new
            {
                ScraperId = g.Key,
                Weight = g.Sum(j => GetPriorityWeight(j.Priority)),
                HighestPriorityJob = g.MinBy(j => (j.Priority, j.ScheduledTime))!
            })
            .OrderByDescending(x => x.Weight)
            .ThenBy(x => x.HighestPriorityJob.Priority)
            .ToList();

        var selected = scraperWeights.FirstOrDefault();
        if (selected != null)
        {
            _logger.LogDebug("Weighted round-robin selecting scraper {ScraperId} with weight {Weight}",
                selected.ScraperId, selected.Weight);
            return selected.HighestPriorityJob;
        }

        return pendingJobs.FirstOrDefault();
    }

    /// <summary>
    /// Least connections: Pick the scraper with fewest currently running jobs.
    /// </summary>
    private ScheduledJob? GetNextLeastConnectionsJob(List<ScheduledJob> pendingJobs, Dictionary<int, int> runningCounts)
    {
        var scraperWithLeastLoad = pendingJobs
            .Where(j => j.ScraperConfigurationId.HasValue)
            .GroupBy(j => j.ScraperConfigurationId!.Value)
            .Select(g => new
            {
                ScraperId = g.Key,
                RunningCount = runningCounts.GetValueOrDefault(g.Key, 0),
                PendingCount = g.Count(),
                HighestPriorityJob = g.MinBy(j => (j.Priority, j.ScheduledTime))!
            })
            .OrderBy(x => x.RunningCount)
            .ThenByDescending(x => x.PendingCount)
            .ThenBy(x => x.HighestPriorityJob.Priority)
            .FirstOrDefault();

        if (scraperWithLeastLoad != null)
        {
            _logger.LogDebug("Least connections selecting scraper {ScraperId} with {RunningCount} running jobs",
                scraperWithLeastLoad.ScraperId, scraperWithLeastLoad.RunningCount);
            return scraperWithLeastLoad.HighestPriorityJob;
        }

        return pendingJobs.FirstOrDefault();
    }

    /// <summary>
    /// Resource-based: Consider estimated duration and pick jobs that won't overload the system.
    /// Prioritizes shorter-running jobs when system load is high.
    /// </summary>
    private ScheduledJob? GetNextResourceBasedJob(
        List<ScheduledJob> pendingJobs,
        Dictionary<int, int> runningCounts,
        int maxConcurrent)
    {
        var runningCount = runningCounts.Values.Sum();

        // Calculate load factor (0-1)
        var loadFactor = (double)runningCount / Math.Max(1, maxConcurrent);

        // When system is heavily loaded, prefer shorter jobs
        // When lightly loaded, prefer by priority
        if (loadFactor > 0.7)
        {
            // High load: prefer shorter estimated duration
            var selected = pendingJobs
                .OrderBy(j => j.EstimatedDurationMinutes ?? 30)
                .ThenBy(j => j.Priority)
                .FirstOrDefault();

            _logger.LogDebug("Resource-based (high load {LoadFactor:P0}): selecting shortest job", loadFactor);
            return selected;
        }
        else
        {
            // Low load: prefer by priority, then group efficiency
            var selected = pendingJobs
                .OrderBy(j => j.Priority)
                .ThenBy(j => j.ScheduledTime)
                .FirstOrDefault();

            _logger.LogDebug("Resource-based (normal load {LoadFactor:P0}): selecting by priority", loadFactor);
            return selected;
        }
    }

    /// <summary>
    /// Performance-based: Use historical success rates to prioritize reliable scrapers.
    /// </summary>
    private ScheduledJob? GetNextPerformanceBasedJob(
        List<ScheduledJob> pendingJobs,
        Dictionary<int, ScraperPerformanceStats>? scraperStats)
    {
        scraperStats ??= new Dictionary<int, ScraperPerformanceStats>();

        // Score each pending job based on scraper performance
        var scoredJobs = pendingJobs
            .Where(j => j.ScraperConfigurationId.HasValue)
            .Select(j =>
            {
                var scraperId = j.ScraperConfigurationId!.Value;
                var stats = scraperStats.GetValueOrDefault(scraperId);
                double successRate = 1.0;
                double productivity = 1.0;

                if (stats != null && stats.TotalRuns > 0)
                {
                    successRate = stats.SuccessRate;
                    productivity = stats.Productivity;
                }

                // Combine priority, success rate, and productivity
                var priorityScore = 5 - (int)j.Priority; // Higher priority = higher score
                var performanceScore = (successRate * 0.6 + productivity * 0.4) * 10;

                return new
                {
                    Job = j,
                    Score = priorityScore + performanceScore,
                    SuccessRate = successRate
                };
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Job.ScheduledTime)
            .FirstOrDefault();

        if (scoredJobs != null)
        {
            _logger.LogDebug("Performance-based selecting job for scraper with {SuccessRate:P0} success rate",
                scoredJobs.SuccessRate);
            return scoredJobs.Job;
        }

        return pendingJobs.FirstOrDefault();
    }

    /// <summary>
    /// Default: Simple priority + scheduled time ordering.
    /// </summary>
    private ScheduledJob? GetNextDefaultJob(List<ScheduledJob> pendingJobs)
    {
        return pendingJobs
            .OrderBy(j => j.Priority)
            .ThenBy(j => j.ScheduledTime)
            .FirstOrDefault();
    }

    public int GetRunningScraperCount(IEnumerable<ScheduledJob> jobs)
    {
        return jobs
            .Count(j => j.Status == JobStatus.Running
                     && j.JobType == JobType.Scraper
                     && !j.IsArchived);
    }

    public Dictionary<int, int> GetRunningJobCountsByScraper(IEnumerable<ScheduledJob> jobs)
    {
        return jobs
            .Where(j => j.Status == JobStatus.Running
                     && j.JobType == JobType.Scraper
                     && j.ScraperConfigurationId.HasValue
                     && !j.IsArchived)
            .GroupBy(j => j.ScraperConfigurationId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public List<ScheduledJob> GetPendingJobsForScraper(IEnumerable<ScheduledJob> jobs, int scraperId)
    {
        return jobs
            .Where(j => j.ScraperConfigurationId == scraperId
                     && j.Status == JobStatus.Scheduled
                     && j.ScheduledTime <= DateTime.UtcNow
                     && !j.IsArchived)
            .OrderBy(j => j.Priority)
            .ThenBy(j => j.ScheduledTime)
            .ToList();
    }

    public int GetPendingScraperJobCount(IEnumerable<ScheduledJob> jobs)
    {
        return GetPendingScraperJobs(jobs).Count();
    }

    public IEnumerable<ScheduledJob> GetPendingScraperJobs(IEnumerable<ScheduledJob> jobs)
    {
        return jobs.Where(j => j.ScheduledTime <= DateTime.UtcNow
                     && j.Status == JobStatus.Scheduled
                     && j.JobType == JobType.Scraper
                     && !j.IsArchived);
    }

    public int GetPriorityWeight(JobPriority priority)
    {
        return priority switch
        {
            JobPriority.Emergency => 16,
            JobPriority.Critical => 8,
            JobPriority.High => 4,
            JobPriority.Normal => 2,
            JobPriority.Low => 1,
            _ => 1
        };
    }
}
