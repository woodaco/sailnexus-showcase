using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Analytics and Reporting Engine

    public async Task<ScheduleAnalytics> GenerateScheduleAnalyticsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions, IEnumerable<ScheduleConflict> conflicts, DateTime fromDate, DateTime toDate)
    {
        var jobsList = jobs.ToList();
        var executionsList = executions.ToList();
        var conflictsList = conflicts.ToList();

        var analytics = new ScheduleAnalytics
        {
            AnalysisDate = DateTime.UtcNow,
            PeriodStartDate = fromDate,
            PeriodEndDate = toDate,
            TotalJobs = jobsList.Count,
            CompletedJobs = jobsList.Count(j => j.Status == JobStatus.Completed),
            FailedJobs = jobsList.Count(j => j.Status == JobStatus.Failed),
            RunningJobs = jobsList.Count(j => j.Status == JobStatus.Running),
            PendingJobs = jobsList.Count(j => j.Status == JobStatus.Scheduled),
            OverallHealthStatus = await AssessScheduleHealthAsync(jobsList, conflictsList)
        };

        // Calculate performance metrics
        var performanceMetrics = await CalculatePerformanceMetricsAsync(jobsList, executionsList);
        analytics.OverallSuccessRate = performanceMetrics.GetValueOrDefault("OverallSuccessRate", 100.0);
        analytics.AverageExecutionTimeMinutes = performanceMetrics.GetValueOrDefault("AverageExecutionTime", 0) / 60.0;

        // Calculate resource utilization
        analytics.ScheduleUtilizationRate = await CalculateSystemCapacityUtilizationAsync(jobsList, fromDate, toDate);
        analytics.LoadBalancingScore = await CalculateScheduleEfficiencyScoreAsync(jobsList);

        // Calculate conflict resolution rate
        var totalConflicts = conflictsList.Count;
        var resolvedConflicts = conflictsList.Count(c => c.IsResolved);
        analytics.ConflictResolutionRate = totalConflicts > 0 ? (resolvedConflicts * 100.0 / totalConflicts) : 100.0;

        return analytics;
    }

    public Task<ScheduleStatisticsDto> CalculateScheduleStatisticsAsync(IEnumerable<ScheduledJob> jobs)
    {
        var jobsList = jobs.ToList();

        return Task.FromResult(new ScheduleStatisticsDto
        {
            TotalJobs = jobsList.Count,
            ActiveJobs = jobsList.Count(j => j.Status == JobStatus.Running || j.Status == JobStatus.Scheduled),
            CompletedJobs = jobsList.Count(j => j.Status == JobStatus.Completed),
            FailedJobs = jobsList.Count(j => j.Status == JobStatus.Failed),
            RecurringJobs = jobsList.Count(j => j.IsRecurring),
            OverdueJobs = jobsList.Count(j => j.IsOverdue)
        });
    }

    public async Task<Dictionary<int, Dictionary<string, double>>> GenerateScraperPerformanceReportAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var report = new Dictionary<int, Dictionary<string, double>>();
        // Only include scraper jobs (exclude system jobs which have null ScraperConfigurationId)
        var scraperJobs = jobs.Where(j => j.ScraperConfigurationId.HasValue);
        var scraperGroups = scraperJobs.GroupBy(j => j.ScraperConfigurationId!.Value);

        foreach (var group in scraperGroups)
        {
            var groupJobs = group.ToList();
            var scraperExecutions = executions.Where(e => groupJobs.Any(j => j.Id == e.ScheduledJobId));

            var metrics = await CalculatePerformanceMetricsAsync(groupJobs, scraperExecutions);
            report[group.Key] = metrics;
        }

        return report;
    }

    public Task<Dictionary<int, int>> CalculateHourlyDistributionAsync(IEnumerable<ScheduledJob> jobs)
    {
        var distribution = new Dictionary<int, int>();

        // Initialize all hours
        for (int hour = 0; hour < 24; hour++)
        {
            distribution[hour] = 0;
        }

        foreach (var job in jobs)
        {
            distribution[job.ScheduledTime.Hour]++;
        }

        return Task.FromResult(distribution);
    }

    public Task<Dictionary<DayOfWeek, int>> CalculateDailyDistributionAsync(IEnumerable<ScheduledJob> jobs)
    {
        var distribution = new Dictionary<DayOfWeek, int>();

        // Initialize all days
        foreach (DayOfWeek day in Enum.GetValues<DayOfWeek>())
        {
            distribution[day] = 0;
        }

        foreach (var job in jobs)
        {
            distribution[job.ScheduledTime.DayOfWeek]++;
        }

        return Task.FromResult(distribution);
    }

    public Task<Dictionary<JobPriority, int>> CalculatePriorityDistributionAsync(IEnumerable<ScheduledJob> jobs)
    {
        var distribution = new Dictionary<JobPriority, int>();

        foreach (JobPriority priority in Enum.GetValues<JobPriority>())
        {
            distribution[priority] = 0;
        }

        foreach (var job in jobs)
        {
            distribution[job.Priority]++;
        }

        return Task.FromResult(distribution);
    }

    #endregion

}
