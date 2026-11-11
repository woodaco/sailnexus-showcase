using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for schedule maintenance logic.
/// No DbContext dependencies - receives all data as parameters.
/// </summary>
public class ScheduleMaintenanceService : IScheduleMaintenanceService
{
    private readonly ILogger<ScheduleMaintenanceService> _logger;

    public ScheduleMaintenanceService(ILogger<ScheduleMaintenanceService> logger)
    {
        _logger = logger;
    }

    public IEnumerable<ScheduledJob> GetJobsToArchive(
        IEnumerable<ScheduledJob> jobs,
        DateTime cutoffDate)
    {
        return jobs.Where(j =>
            !j.IsArchived &&
            (j.Status == JobStatus.Completed || j.Status == JobStatus.Failed || j.Status == JobStatus.Cancelled) &&
            j.LastRunTime.HasValue &&
            j.LastRunTime.Value < cutoffDate);
    }

    public IEnumerable<ScheduledJob> MarkJobsAsArchived(IEnumerable<ScheduledJob> jobs)
    {
        foreach (var job in jobs)
        {
            job.IsArchived = true;
            job.ArchivedAt = DateTime.UtcNow;
            job.LastModifiedDate = DateTime.UtcNow;
        }

        return jobs;
    }

    public IEnumerable<ScheduledJobExecution> GetExecutionsToArchive(
        IEnumerable<ScheduledJobExecution> executions,
        int maxExecutionsPerJob = 100)
    {
        // Group by job and keep only the most recent maxExecutionsPerJob
        return executions
            .GroupBy(e => e.ScheduledJobId)
            .SelectMany(g => g
                .OrderByDescending(e => e.CreatedDate)
                .Skip(maxExecutionsPerJob));
    }

    // Health-status thresholds expressed as fractions of total jobs.
    // Either failureRate or overdueRate crossing the threshold downgrades the status.
    private const double CriticalRateThreshold = 0.5;
    private const double PoorRateThreshold = 0.2;
    private const double WarningRateThreshold = 0.1;

    public ScheduleHealthStatus CalculateHealthStatus(
        int activeJobCount,
        int runningJobCount,
        int failedJobCount,
        int overdueJobCount)
    {
        var totalJobs = activeJobCount + runningJobCount + failedJobCount;
        if (totalJobs == 0)
            return ScheduleHealthStatus.Excellent;

        var failureRate = (double)failedJobCount / totalJobs;
        var overdueRate = (double)overdueJobCount / totalJobs;

        if (failureRate > CriticalRateThreshold || overdueRate > CriticalRateThreshold)
        {
            _logger.LogWarning("Schedule health is critical - failure rate: {FailureRate:P}, overdue rate: {OverdueRate:P}",
                failureRate, overdueRate);
            return ScheduleHealthStatus.Critical;
        }

        if (failureRate > PoorRateThreshold || overdueRate > PoorRateThreshold)
        {
            _logger.LogWarning("Schedule health is poor - failure rate: {FailureRate:P}, overdue rate: {OverdueRate:P}",
                failureRate, overdueRate);
            return ScheduleHealthStatus.Poor;
        }

        if (failureRate > WarningRateThreshold || overdueRate > WarningRateThreshold)
        {
            return ScheduleHealthStatus.Warning;
        }

        return ScheduleHealthStatus.Excellent;
    }

    public IEnumerable<ScheduledJob> GetJobsEligibleForRetry(
        IEnumerable<ScheduledJob> failedJobs,
        int maxRetries = 10)
    {
        return failedJobs.Where(j =>
            j.Status == JobStatus.Failed &&
            j.RetryCount < maxRetries &&
            j.CanBeRetried);
    }

    public ScheduledJob PrepareJobForRetry(ScheduledJob job)
    {
        job.RetryCount++;
        job.Status = JobStatus.Scheduled;
        job.LastRetryTime = DateTime.UtcNow;
        job.ScheduledTime = DateTime.UtcNow.AddMinutes(job.RetryDelayMinutes);
        job.LastModifiedDate = DateTime.UtcNow;

        _logger.LogInformation("Prepared job {JobId} for retry attempt {RetryCount}",
            job.Id, job.RetryCount);

        return job;
    }

    public IEnumerable<string> ValidateScheduleIntegrity(
        IEnumerable<ScheduledJobExecution> orphanedExecutions,
        IEnumerable<ScheduledJob> jobsWithoutConfig)
    {
        var issues = new List<string>();

        var orphanedList = orphanedExecutions.ToList();
        if (orphanedList.Count > 0)
        {
            issues.Add($"Found {orphanedList.Count} orphaned executions without parent jobs");
        }

        var noConfigList = jobsWithoutConfig.ToList();
        if (noConfigList.Count > 0)
        {
            issues.Add($"Found {noConfigList.Count} scraper jobs without valid scraper configuration");
        }

        return issues;
    }

    public MaintenanceMetricsDto CalculateMaintenanceMetrics(
        int totalJobs,
        int activeJobs,
        int completedJobs,
        int failedJobs,
        int totalExecutions)
    {
        return new MaintenanceMetricsDto
        {
            TotalJobs = totalJobs,
            ActiveJobs = activeJobs,
            CompletedJobs = completedJobs,
            FailedJobs = failedJobs,
            TotalExecutions = totalExecutions,
            SuccessRate = totalJobs > 0 ? Math.Round((double)completedJobs / totalJobs * 100, 2) : 0,
            FailureRate = totalJobs > 0 ? Math.Round((double)failedJobs / totalJobs * 100, 2) : 0,
            AverageExecutionsPerJob = totalJobs > 0 ? Math.Round((double)totalExecutions / totalJobs, 2) : 0,
            LastCalculated = DateTime.UtcNow
        };
    }
}
