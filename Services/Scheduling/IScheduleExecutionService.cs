using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for job execution logic without database dependencies.
/// Receives all necessary data as parameters and returns execution results.
/// Database operations are handled by ScheduleManager.
/// </summary>
public interface IScheduleExecutionService
{
    Task<JobExecutionResult> ExecuteJobAsync(
        ScheduledJob job,
        ScraperConfiguration? scraperConfig,
        CancellationToken cancellationToken = default);

    ScheduledJobExecution CreateExecutionRecord(int scheduledJobId);

    ScheduledJobExecution CompleteExecution(
        ScheduledJobExecution execution,
        bool success,
        string? result = null,
        string? errorMessage = null);

    ScheduledJobExecution CancelExecution(ScheduledJobExecution execution);

    bool IsJobRunning(IEnumerable<ScheduledJobExecution> executions);

    /// <summary>
    /// Estimates job duration based on historical executions.
    /// </summary>
    TimeSpan EstimateDuration(IEnumerable<ScheduledJobExecution> executions);

    IEnumerable<ScheduledJobExecution> GetActiveExecutions(IEnumerable<ScheduledJobExecution> executions);

    /// <summary>
    /// Identifies stale executions that have been running too long.
    /// </summary>
    IEnumerable<ScheduledJobExecution> GetStaleExecutions(
        IEnumerable<ScheduledJobExecution> executions,
        int maxRunningMinutes);
}

/// <summary>
/// Result from executing a scheduled job.
/// </summary>
public class JobExecutionResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? CompletedAt { get; set; }
    public double? DurationSeconds { get; set; }
}
