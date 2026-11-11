using Hangfire;
using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Jobs;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Scheduling.BackgroundJobs;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for Hangfire/background job scheduling operations.
/// No DbContext dependencies - interacts only with external Hangfire system.
/// All database operations are handled by ScheduleManager.
/// </summary>
public class ScheduleService : IScheduleService
{
    private readonly ILogger<ScheduleService> _logger;
    private readonly IBackgroundJobEnqueuer _backgroundJobEnqueuer;
    private readonly IBackgroundJobCanceller _backgroundJobCanceller;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public ScheduleService(
        ILogger<ScheduleService> logger,
        IBackgroundJobEnqueuer backgroundJobEnqueuer,
        IBackgroundJobCanceller backgroundJobCanceller,
        IBackgroundJobClient backgroundJobClient)
    {
        _logger = logger;
        _backgroundJobEnqueuer = backgroundJobEnqueuer;
        _backgroundJobCanceller = backgroundJobCanceller;
        _backgroundJobClient = backgroundJobClient;
    }

    public async Task<bool> ScheduleJobAsync(int jobId, DateTime startTime, CancellationToken cancellationToken = default)
    {
        try
        {
            var delay = startTime - DateTime.UtcNow;

            if (delay <= TimeSpan.Zero)
            {
                // Job is due now or in the past, trigger immediately
                _logger.LogInformation("Job {JobId} start time is in the past, triggering immediately", jobId);
                var hangfireId = await TriggerImmediateExecution(jobId);
                return !string.IsNullOrEmpty(hangfireId);
            }

            // Schedule for future execution using the background job service
            var hangfireJobId = await _backgroundJobEnqueuer.ScheduleJobAsync<ScheduledJobExecutor>(
                executor => executor.ExecuteJobAsync(jobId, null),
                delay);

            if (!string.IsNullOrEmpty(hangfireJobId))
            {
                _logger.LogInformation("Scheduled job {JobId} with Hangfire, HangfireJobId: {HangfireJobId}, StartTime: {StartTime}",
                    jobId, hangfireJobId, startTime);
                return true;
            }

            _logger.LogWarning("Failed to schedule job {JobId} with Hangfire", jobId);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scheduling job {JobId}", jobId);
            return false;
        }
    }

    public async Task<ScheduledJobDto> RescheduleJobAsync(int jobId, DateTime newScheduleTime, string? currentHangfireJobId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            // Cancel existing schedule using actual Hangfire job ID
            await CancelScheduledJobAsync(currentHangfireJobId);

            // Schedule for new time
            var success = await ScheduleJobAsync(jobId, newScheduleTime);

            return new ScheduledJobDto
            {
                Id = jobId,
                ScheduledTime = newScheduleTime,
                Status = success ? JobStatus.Scheduled.ToString() : JobStatus.Failed.ToString(),
                JobStatus = success ? JobStatus.Scheduled : JobStatus.Failed
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rescheduling job {JobId}", jobId);
            return new ScheduledJobDto
            {
                Id = jobId,
                Status = JobStatus.Failed.ToString(),
                JobStatus = JobStatus.Failed
            };
        }
    }

    public async Task<bool> CancelScheduledJobAsync(string? hangfireJobId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrEmpty(hangfireJobId))
            {
                _logger.LogWarning("Cannot cancel job - no Hangfire job ID provided");
                return false;
            }

            var success = await _backgroundJobCanceller.CancelJobAsync(hangfireJobId);

            if (success)
            {
                _logger.LogInformation("Cancelled Hangfire job {HangfireJobId}", hangfireJobId);
            }
            else
            {
                _logger.LogWarning("Failed to cancel Hangfire job {HangfireJobId} - may not be scheduled", hangfireJobId);
            }

            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling Hangfire job {HangfireJobId}", hangfireJobId);
            return false;
        }
    }

    public async Task<bool> PauseScheduledJobAsync(string? hangfireJobId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Pausing removes from Hangfire queue (the Manager keeps job state in database)
            return await CancelScheduledJobAsync(hangfireJobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pausing Hangfire job {HangfireJobId}", hangfireJobId);
            return false;
        }
    }

    public async Task<bool> ResumeScheduledJobAsync(int jobId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Re-schedule the job for immediate execution
            var hangfireJobId = await TriggerImmediateExecution(jobId);
            return !string.IsNullOrEmpty(hangfireJobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resuming job {JobId}", jobId);
            return false;
        }
    }

    public async Task<string> ScheduleRecurringJobAsync(int jobId, string cronExpression, string? timeZone = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!ValidateCronExpression(cronExpression))
            {
                _logger.LogWarning("Invalid cron expression for recurring job {JobId}: {CronExpression}",
                    jobId, cronExpression);
                return string.Empty;
            }

            var recurringJobId = $"recurring-job-{jobId}";
            var tz = timeZone != null ? TimeZoneInfo.FindSystemTimeZoneById(timeZone) : TimeZoneInfo.Local;

            // Use the background job service for recurring jobs
            var result = await _backgroundJobEnqueuer.ScheduleRecurringJobAsync<ScheduledJobExecutor>(
                recurringJobId,
                executor => executor.ExecuteJobAsync(jobId, null),
                cronExpression,
                tz);

            _logger.LogInformation("Scheduled recurring job {JobId} with cron: {CronExpression}, RecurringJobId: {RecurringJobId}",
                jobId, cronExpression, result);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scheduling recurring job {JobId}", jobId);
            return string.Empty;
        }
    }

    public async Task RemoveRecurringJobAsync(int jobId, CancellationToken cancellationToken = default)
    {
        try
        {
            var recurringJobId = $"recurring-job-{jobId}";
            await _backgroundJobCanceller.CancelRecurringJobAsync(recurringJobId);
            _logger.LogInformation("Removed recurring job {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing recurring job {JobId}", jobId);
        }
    }

    public bool ValidateCronExpression(string cronExpression)
    {
        if (string.IsNullOrWhiteSpace(cronExpression))
            return false;

        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            return schedule != null;
        }
        catch
        {
            return false;
        }
    }

    public IEnumerable<DateTime> GetNextOccurrences(string cronExpression, int count, DateTime? startFrom = null)
    {
        var occurrences = new List<DateTime>();

        if (string.IsNullOrWhiteSpace(cronExpression))
            return occurrences;

        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            var start = startFrom ?? DateTime.UtcNow;
            var current = start;

            for (int i = 0; i < count; i++)
            {
                current = schedule.GetNextOccurrence(current);
                occurrences.Add(current);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error calculating occurrences for cron expression: {CronExpression}",
                cronExpression);
        }

        return occurrences;
    }

    public async Task<string?> TriggerImmediateExecution(int jobId, int? executionId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var hangfireJobId = await _backgroundJobEnqueuer.EnqueueJobAsync<ScheduledJobExecutor>(
                executor => executor.ExecuteJobAsync(jobId, executionId));

            if (!string.IsNullOrEmpty(hangfireJobId))
            {
                _logger.LogInformation("Enqueued job {JobId} for immediate execution, HangfireJobId: {HangfireJobId}, ExecutionId: {ExecutionId}",
                    jobId, hangfireJobId, executionId);
                return hangfireJobId;
            }

            _logger.LogWarning("Failed to enqueue job {JobId}", jobId);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering immediate execution for job {JobId}", jobId);
            return null;
        }
    }
}
