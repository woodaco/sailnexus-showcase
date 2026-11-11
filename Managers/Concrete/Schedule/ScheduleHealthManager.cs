using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Schedule-wide health, capacity snapshot, and the admin-dashboard
/// composite (god-class split, T-0688 — formerly the public surface of
/// <c>ScheduleManager.Dashboard.cs</c>). Depends on the narrow CRUD,
/// conflict, and analytics managers because <c>GetDashboardDataAsync</c>
/// stitches their results together — same composition the god class did
/// implicitly across its own partials.
/// </summary>
public class ScheduleHealthManager : IScheduleHealthManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleJobCrudManager _jobCrudManager;
    private readonly IScheduleConflictManager _conflictManager;
    private readonly IScheduleAnalyticsManager _analyticsManager;
    private readonly ILogger<ScheduleHealthManager> _logger;

    public ScheduleHealthManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleJobCrudManager jobCrudManager,
        IScheduleConflictManager conflictManager,
        IScheduleAnalyticsManager analyticsManager,
        ILogger<ScheduleHealthManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _jobCrudManager = jobCrudManager;
        _conflictManager = conflictManager;
        _analyticsManager = analyticsManager;
        _logger = logger;
    }

    public async Task<ScheduleHealthStatus> GetScheduleHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting schedule health status");

        var jobs = await GetAllActiveJobsAsync();
        var conflicts = await _scheduleRepository.GetUnresolvedConflictsAsync();

        var recentExecutions = new List<ScheduledJobExecution>();
        var recentDate = DateTime.UtcNow.AddDays(-7);

        foreach (var job in jobs.Take(50)) // Limit for performance
        {
            var executions = await _scheduleRepository.GetJobExecutionsAsync(job.Id);
            recentExecutions.AddRange(executions.Where(e => e.CreatedDate >= recentDate));
        }

        return await _scheduleEngine.CalculateOverallHealthStatusAsync(jobs, conflicts, recentExecutions);
    }

    public async Task<SystemCapacityDto> GetSystemCapacityAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await GetAllActiveJobsAsync();
        var jobsList = jobs.ToList();
        var runningJobs = jobsList.Where(j => j.Status == JobStatus.Running).ToList();
        var pendingJobs = jobsList.Where(j => j.Status == JobStatus.Draft).ToList();

        var capacity = new SystemCapacityDto
        {
            TotalJobs = jobsList.Count,
            RunningJobs = runningJobs.Count,
            PendingJobs = pendingJobs.Count,
            CapacityUtilization = runningJobs.Count / Math.Max(1.0, jobsList.Count) * 100
        };

        // Add scraper-specific capacity info (only for scraper jobs, exclude system jobs)
        var scraperGroups = jobsList
            .Where(j => j.ScraperConfigurationId.HasValue)
            .GroupBy(j => j.ScraperConfigurationId!.Value)
            .ToList();

        foreach (var group in scraperGroups)
        {
            var scraperJobs = group.ToList();
            capacity.ScraperJobCounts[group.Key] = scraperJobs.Count(j => j.Status == JobStatus.Running);
        }

        capacity.TotalScrapers = scraperGroups.Count;
        capacity.AverageJobsPerScraper = scraperGroups.Count > 0
            ? (double)jobsList.Count(j => j.ScraperConfigurationId.HasValue) / scraperGroups.Count
            : 0;

        return capacity;
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsRequiringAttentionAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _scheduleRepository.GetJobsRequiringAttentionAsync();
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<ScheduleDashboardData> GetDashboardDataAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting dashboard data");

        var jobs = (await _jobCrudManager.GetScheduledJobsAsync(userId: null, status: null, fromDate: null, toDate: null, cancellationToken: cancellationToken)).ToList();
        var conflicts = (await _conflictManager.GetConflictsAsync(false, cancellationToken)).ToList();
        var analytics = await _analyticsManager.GetAnalyticsAsync(null, null, cancellationToken);
        var health = await GetScheduleHealthAsync(cancellationToken);

        var today = DateTime.UtcNow.Date;

        return new ScheduleDashboardData
        {
            Summary = new DashboardSummary
            {
                TotalJobs = jobs.Count,
                ActiveJobs = jobs.Count(j => j.JobStatus == JobStatus.Running ||
                                              j.JobStatus == JobStatus.Pending ||
                                              j.JobStatus == JobStatus.Draft ||
                                              j.JobStatus == JobStatus.Scheduled),
                CompletedToday = jobs.Count(j => j.JobStatus == JobStatus.Completed &&
                                                  j.LastRunTime?.Date == today),
                FailedToday = jobs.Count(j => j.JobStatus == JobStatus.Failed &&
                                               j.LastRunTime?.Date == today),
                SuccessRate = analytics?.SuccessRate ?? 0,
                AvgExecutionTime = analytics?.AverageExecutionTimeMinutes ?? 0,
                NextJobTime = jobs
                    .Where(j => j.StartTime > DateTime.UtcNow &&
                               (j.JobStatus == JobStatus.Draft ||
                                j.JobStatus == JobStatus.Pending ||
                                j.JobStatus == JobStatus.Scheduled))
                    .OrderBy(j => j.StartTime)
                    .FirstOrDefault()?.StartTime
            },
            RecentJobs = jobs
                .OrderByDescending(j => j.LastRunTime ?? j.StartTime)
                .Take(10)
                .ToList(),
            UpcomingJobs = jobs
                .Where(j => j.StartTime > DateTime.UtcNow)
                .OrderBy(j => j.StartTime)
                .Take(10)
                .ToList(),
            Conflicts = conflicts,
            Analytics = analytics,
            SystemHealth = new SystemHealthData
            {
                Status = health,
                CpuUsage = 0, // Placeholder - would need actual system monitoring
                MemoryUsage = 0,
                QueueDepth = jobs.Count(j => j.JobStatus == JobStatus.Draft ||
                                              j.JobStatus == JobStatus.Pending ||
                                              j.JobStatus == JobStatus.Scheduled),
                Alerts = new List<string>()
            }
        };
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
