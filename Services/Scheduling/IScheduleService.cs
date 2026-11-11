using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for Hangfire/background job scheduling operations.
/// No DbContext dependencies - all data operations are handled by ScheduleManager.
/// This service interacts with the external Hangfire scheduling system.
/// </summary>
public interface IScheduleService
{
    /// <summary>
    /// Schedules a job with Hangfire for the specified start time.
    /// Returns true if successfully scheduled.
    /// </summary>
    Task<bool> ScheduleJobAsync(int jobId, DateTime startTime, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reschedules an existing Hangfire job to a new time.
    /// Requires the current Hangfire job ID to cancel the old schedule.
    /// Returns the ScheduledJobDto with updated scheduling info.
    /// </summary>
    Task<ScheduledJobDto> RescheduleJobAsync(int jobId, DateTime newScheduleTime, string? currentHangfireJobId = null, CancellationToken cancellationToken = default);

    Task<bool> CancelScheduledJobAsync(string? hangfireJobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pauses a scheduled job (removes from Hangfire but keeps state).
    /// Requires the actual Hangfire job ID to cancel properly.
    /// Returns true if successfully paused.
    /// </summary>
    Task<bool> PauseScheduledJobAsync(string? hangfireJobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resumes a paused job by rescheduling with Hangfire.
    /// Returns true if successfully resumed.
    /// </summary>
    Task<bool> ResumeScheduledJobAsync(int jobId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedules a recurring job based on cron expression.
    /// Returns the Hangfire recurring job ID.
    /// </summary>
    Task<string> ScheduleRecurringJobAsync(int jobId, string cronExpression, string? timeZone = null, CancellationToken cancellationToken = default);

    Task RemoveRecurringJobAsync(int jobId, CancellationToken cancellationToken = default);

    bool ValidateCronExpression(string cronExpression);
    IEnumerable<DateTime> GetNextOccurrences(string cronExpression, int count, DateTime? startFrom = null);

    Task<string?> TriggerImmediateExecution(int jobId, int? executionId = null, CancellationToken cancellationToken = default);
}
