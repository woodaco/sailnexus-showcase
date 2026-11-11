using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for schedule maintenance logic.
/// No DbContext dependencies - receives all data as parameters and returns results.
/// Database operations are handled by ScheduleManager.
/// </summary>
public interface IScheduleMaintenanceService
{
    /// <summary>
    /// Gets jobs that should be archived based on cutoff date.
    /// Returns the jobs that need to be marked as archived.
    /// </summary>
    IEnumerable<ScheduledJob> GetJobsToArchive(
        IEnumerable<ScheduledJob> jobs,
        DateTime cutoffDate);

    IEnumerable<ScheduledJob> MarkJobsAsArchived(IEnumerable<ScheduledJob> jobs);

    /// <summary>
    /// Gets executions that should be removed based on limit per job.
    /// </summary>
    IEnumerable<ScheduledJobExecution> GetExecutionsToArchive(
        IEnumerable<ScheduledJobExecution> executions,
        int maxExecutionsPerJob = 100);

    ScheduleHealthStatus CalculateHealthStatus(
        int activeJobCount,
        int runningJobCount,
        int failedJobCount,
        int overdueJobCount);

    /// <summary>
    /// Gets failed jobs that are eligible for retry.
    /// Returns jobs that should be scheduled for retry.
    /// </summary>
    IEnumerable<ScheduledJob> GetJobsEligibleForRetry(
        IEnumerable<ScheduledJob> failedJobs,
        int maxRetries = 10);

    /// <summary>
    /// Prepares a job for retry by updating its status and retry count.
    /// Returns the updated job.
    /// </summary>
    ScheduledJob PrepareJobForRetry(ScheduledJob job);

    IEnumerable<string> ValidateScheduleIntegrity(
        IEnumerable<ScheduledJobExecution> orphanedExecutions,
        IEnumerable<ScheduledJob> jobsWithoutConfig);

    MaintenanceMetricsDto CalculateMaintenanceMetrics(
        int totalJobs,
        int activeJobs,
        int completedJobs,
        int failedJobs,
        int totalExecutions);
}
