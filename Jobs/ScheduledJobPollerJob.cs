using Hangfire;
using Microsoft.EntityFrameworkCore;
using NCrontab;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Configuration;
using SailNexus.Services.Scheduling;
using SailNexus.Services.Scrapers;

namespace SailNexus.Jobs;

public class ScheduledJobPollerJob
{
    private readonly IScheduleExecutionService _executionService;
    private readonly ISystemJobExecutorService _systemJobExecutor;
    private readonly ISchedulingStrategyService _strategyService;
    private readonly SailboatNexusContext _context;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly IScraperConcurrencyGate _concurrencyGate;
    private readonly ILogger<ScheduledJobPollerJob> _logger;

    // Round-robin cursor for scraper selection — Interlocked because Hangfire
    // may run this job on multiple workers concurrently.
    private static int _lastExecutedScraperId;

    public ScheduledJobPollerJob(
        IScheduleExecutionService executionService,
        ISystemJobExecutorService systemJobExecutor,
        ISchedulingStrategyService strategyService,
        SailboatNexusContext context,
        ISystemSettingsLiveStore liveStore,
        IScraperConcurrencyGate concurrencyGate,
        ILogger<ScheduledJobPollerJob> logger)
    {
        _executionService = executionService;
        _systemJobExecutor = systemJobExecutor;
        _strategyService = strategyService;
        _context = context;
        _liveStore = liveStore;
        _concurrencyGate = concurrencyGate;
        _logger = logger;
    }

    // Don't retry the poller itself — it runs every minute.
    [AutomaticRetry(Attempts = 0)]
    [Queue("scheduling")]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("ScheduledJobPollerJob starting - checking for due jobs");

        try
        {
            var settings = _liveStore.Current;

            var allJobs = await _context.ScheduledJobs
                .Include(j => j.ScraperConfiguration)
                .Where(j => !j.IsArchived)
                .ToListAsync(cancellationToken);

            // Claim one job per iteration atomically to prevent duplicate execution.
            while (!cancellationToken.IsCancellationRequested)
            {
                // The gate sees every scraper path (poller, manual run, watched-boat
                // rescrape, enrichment), not just the rows marked Running in SQL.
                if (_concurrencyGate.AvailablePermits == 0)
                {
                    _logger.LogDebug(
                        "Scraper concurrency gate full ({InUse}/{Max}), waiting for next poll cycle",
                        _concurrencyGate.InUseCount, _concurrencyGate.MaxPermits);

                    // System jobs don't go through the scraper gate — keep draining them.
                    var systemJobId = await ClaimNextDueSystemJobAsync(cancellationToken);
                    if (systemJobId.HasValue)
                    {
                        var systemJob = await _context.ScheduledJobs
                            .Include(j => j.ScraperConfiguration)
                            .FirstOrDefaultAsync(j => j.Id == systemJobId.Value, cancellationToken);
                        if (systemJob != null)
                        {
                            await ExecuteJobAsync(systemJob, cancellationToken);
                            // Refresh after execute — ExecuteUpdateAsync inside ClaimJobAsync
                            // bypasses change tracking, so the local list is stale.
                            allJobs = await RefreshJobListAsync(cancellationToken);
                            continue;
                        }
                    }
                    break;
                }

                var runningJobCounts = _strategyService.GetRunningJobCountsByScraper(allJobs);

                // Pass the gate's MaxPermits so load-factor calc matches the real ceiling.
                var lastScraperId = Volatile.Read(ref _lastExecutedScraperId);
                var nextJob = _strategyService.GetNextJobToRun(
                    settings.LoadBalancingStrategy,
                    allJobs,
                    runningJobCounts,
                    lastScraperId == 0 ? null : lastScraperId,
                    _concurrencyGate.MaxPermits);

                if (nextJob == null)
                {
                    // No scraper jobs pending - check for system maintenance jobs
                    var systemJobId = await ClaimNextDueSystemJobAsync(cancellationToken);
                    if (!systemJobId.HasValue)
                    {
                        _logger.LogDebug("No more due scheduled jobs found");
                        break;
                    }

                    var systemJob = await _context.ScheduledJobs
                        .Include(j => j.ScraperConfiguration)
                        .FirstOrDefaultAsync(j => j.Id == systemJobId.Value, cancellationToken);
                    if (systemJob != null)
                    {
                        await ExecuteJobAsync(systemJob, cancellationToken);
                        allJobs = await RefreshJobListAsync(cancellationToken);
                    }
                    continue;
                }

                // Another Hangfire worker may have claimed this row between our
                // in-memory peek and now — the atomic ClaimJobAsync settles it.
                var claimed = await ClaimJobAsync(nextJob.Id, cancellationToken);

                if (!claimed)
                {
                    _logger.LogDebug("Job {JobId} ({JobName}) was already claimed by another process",
                        nextJob.Id, nextJob.JobName);
                    allJobs.Remove(nextJob);
                    continue;
                }

                // Reload — ExecuteUpdateAsync in ClaimJobAsync bypasses EF change tracking.
                var job = await _context.ScheduledJobs
                    .Include(j => j.ScraperConfiguration)
                    .FirstOrDefaultAsync(j => j.Id == nextJob.Id, cancellationToken);

                if (job != null)
                {
                    await ExecuteJobAsync(job, cancellationToken);

                    if (job.ScraperConfigurationId.HasValue)
                    {
                        Interlocked.Exchange(ref _lastExecutedScraperId, job.ScraperConfigurationId.Value);
                    }

                    allJobs = await RefreshJobListAsync(cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ScheduledJobPollerJob execution");
            throw;
        }
    }

    private Task<List<ScheduledJob>> RefreshJobListAsync(CancellationToken cancellationToken)
    {
        return _context.ScheduledJobs
            .Include(j => j.ScraperConfiguration)
            .Where(j => !j.IsArchived)
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> ClaimJobAsync(int jobId, CancellationToken cancellationToken)
    {
        var updatedCount = await _context.ScheduledJobs
            .Where(j => j.Id == jobId && j.Status == JobStatus.Scheduled)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(j => j.Status, JobStatus.Running)
                .SetProperty(j => j.StartedTime, DateTime.UtcNow)
                .SetProperty(j => j.LastRunTime, DateTime.UtcNow),
                cancellationToken);

        return updatedCount > 0;
    }

    /// <summary>
    /// Atomically claim the next due system job (non-scraper jobs).
    /// System jobs are not subject to concurrent scraper limits.
    /// Uses iterative approach with a maximum of 20 attempts to avoid unbounded recursion.
    /// </summary>
    private async Task<int?> ClaimNextDueSystemJobAsync(CancellationToken cancellationToken)
    {
        const int maxAttempts = 20;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            // Find the next due system job
            var dueJob = await _context.ScheduledJobs
                .Where(j => j.ScheduledTime <= DateTime.UtcNow
                         && j.Status == JobStatus.Scheduled
                         && j.JobType == JobType.System
                         && !j.IsArchived)
                .OrderBy(j => j.Priority)
                .ThenBy(j => j.ScheduledTime)
                .Select(j => new { j.Id, j.JobName })
                .FirstOrDefaultAsync(cancellationToken);

            if (dueJob == null)
            {
                return null;
            }

            // Atomically update this specific job's status to Running
            var claimed = await ClaimJobAsync(dueJob.Id, cancellationToken);

            if (claimed)
            {
                _logger.LogInformation("Claimed system job {JobId} ({JobName}) for execution",
                    dueJob.Id, dueJob.JobName);
                return dueJob.Id;
            }

            // Another process already claimed this job - try the next one
            _logger.LogDebug("System job {JobId} ({JobName}) was already claimed by another process",
                dueJob.Id, dueJob.JobName);
        }

        _logger.LogWarning("Failed to claim a system job after {MaxAttempts} attempts", maxAttempts);
        return null;
    }

    /// <summary>
    /// Execute a single scheduled job with proper status tracking.
    /// Handles both scraper jobs and system maintenance jobs.
    /// Uses pure execution service for job execution logic.
    /// </summary>
    private async Task ExecuteJobAsync(ScheduledJob job, CancellationToken cancellationToken)
    {
        var jobTypeStr = job.JobType == JobType.System
            ? $"System:{job.SystemJobType}"
            : $"Scraper:{job.ScraperConfigurationId}";

        _logger.LogInformation(
            "Executing scheduled job {JobId} ({JobName}) [{JobType}]",
            job.Id, job.JobName, jobTypeStr);

        ScheduledJobExecution? execution = null;

        try
        {
            // Create execution record using pure service
            execution = _executionService.CreateExecutionRecord(job.Id);
            _context.ScheduledJobExecutions.Add(execution);
            await _context.SaveChangesAsync(cancellationToken);

            // Execute the job using pure service (handles external system calls)
            var result = await _executionService.ExecuteJobAsync(
                job,
                job.ScraperConfiguration,
                cancellationToken);

            // Update execution with result using pure service
            execution = _executionService.CompleteExecution(
                execution,
                result.Success,
                result.Message,
                result.ErrorMessage);

            if (result.Success)
            {
                _logger.LogInformation(
                    "Scheduled job {JobId} ({JobName}) executed successfully",
                    job.Id, job.JobName);

                // Update success metrics
                job.TotalSuccessfulExecutions++;
                job.SuccessCount++;
                job.LastSuccessTime = DateTime.UtcNow;

                // Handle recurring jobs - schedule next occurrence
                await HandleRecurringJobAsync(job, cancellationToken);
            }
            else
            {
                _logger.LogWarning(
                    "Scheduled job {JobId} ({JobName}) execution failed: {Error}",
                    job.Id, job.JobName, result.ErrorMessage);

                await HandleJobFailureAsync(job, result.ErrorMessage ?? "Unknown error", cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error executing scheduled job {JobId} ({JobName})",
                job.Id, job.JobName);

            // CRITICAL: Mark the execution as failed if it was created
            // Use CancellationToken.None so failure state persists even during shutdown
            if (execution != null)
            {
                execution.Status = JobStatus.Failed;
                execution.CompletedAt = DateTime.UtcNow;
                execution.ErrorMessage = $"Exception during execution: {ex.Message}";
                execution.DurationSeconds = (DateTime.UtcNow - execution.StartedAt).TotalSeconds;
                await _context.SaveChangesAsync(CancellationToken.None);
            }

            await HandleJobFailureAsync(job, ex.Message, cancellationToken);
        }
    }

    private async Task HandleJobFailureAsync(ScheduledJob job, string errorMessage, CancellationToken cancellationToken)
    {
        job.TotalFailedExecutions++;
        job.FailureCount++;
        job.LastFailureTime = DateTime.UtcNow;
        job.LastErrorMessage = errorMessage;
        job.LastErrorTime = DateTime.UtcNow;

        // Check if we can retry
        if (job.RetryCount < job.MaxRetries)
        {
            job.RetryCount++;
            job.LastRetryTime = DateTime.UtcNow;
            job.Status = JobStatus.Retrying;

            // Schedule retry with delay
            job.ScheduledTime = DateTime.UtcNow.AddMinutes(job.RetryDelayMinutes);

            _logger.LogInformation(
                "Scheduled job {JobId} ({JobName}) will retry in {Minutes} minutes (attempt {Attempt}/{MaxAttempts})",
                job.Id, job.JobName, job.RetryDelayMinutes, job.RetryCount, job.MaxRetries);

            // Set back to Scheduled status after a moment so the poller picks it up
            job.Status = JobStatus.Scheduled;
        }
        else
        {
            job.Status = JobStatus.Failed;
            _logger.LogError(
                "Scheduled job {JobId} ({JobName}) failed after {MaxRetries} retries",
                job.Id, job.JobName, job.MaxRetries);

            // For recurring jobs, still schedule next occurrence despite failure
            if (job.IsRecurring)
            {
                await HandleRecurringJobAsync(job, cancellationToken);
            }
        }

        // Use CancellationToken.None so failure state persists even during shutdown
        await _context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Handle recurring job rescheduling after execution.
    /// </summary>
    private async Task HandleRecurringJobAsync(ScheduledJob job, CancellationToken cancellationToken)
    {
        if (!job.IsRecurring)
        {
            // Non-recurring job - mark as completed
            job.Status = JobStatus.Completed;
            job.CompletedTime = DateTime.UtcNow;
            await _context.SaveChangesAsync(CancellationToken.None);
            return;
        }

        // Calculate next occurrence based on cron expression or recurrence type
        DateTime? nextTime = null;

        if (!string.IsNullOrEmpty(job.CronExpression))
        {
            try
            {
                var schedule = CrontabSchedule.Parse(job.CronExpression);
                nextTime = schedule.GetNextOccurrence(DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse cron expression '{Cron}' for job {JobId}",
                    job.CronExpression, job.Id);
            }
        }

        // Fallback to simple recurrence type calculation if no cron or parsing failed
        if (!nextTime.HasValue)
        {
            nextTime = CalculateNextOccurrence(job.RecurrenceType, DateTime.UtcNow);
        }

        // Check if we've exceeded recurrence end date or max occurrences
        if (job.RecurrenceEndDate.HasValue && nextTime > job.RecurrenceEndDate)
        {
            _logger.LogInformation(
                "Recurring job {JobId} ({JobName}) has reached its end date",
                job.Id, job.JobName);
            job.Status = JobStatus.Completed;
            job.CompletedTime = DateTime.UtcNow;
        }
        else if (job.MaxOccurrences.HasValue && job.TotalExecutions >= job.MaxOccurrences)
        {
            _logger.LogInformation(
                "Recurring job {JobId} ({JobName}) has reached max occurrences ({Max})",
                job.Id, job.JobName, job.MaxOccurrences);
            job.Status = JobStatus.Completed;
            job.CompletedTime = DateTime.UtcNow;
        }
        else if (nextTime.HasValue)
        {
            // Schedule next occurrence
            job.ScheduledTime = nextTime.Value;
            job.NextScheduledTime = nextTime.Value;
            job.NextRunTime = nextTime.Value;
            job.Status = JobStatus.Scheduled;
            job.StartedTime = null;
            job.CompletedTime = null;
            job.RetryCount = 0; // Reset retry count for next occurrence

            _logger.LogInformation(
                "Recurring job {JobId} ({JobName}) rescheduled for {NextTime}",
                job.Id, job.JobName, nextTime.Value);
        }
        else
        {
            // Couldn't calculate next time - mark as completed
            _logger.LogWarning(
                "Could not calculate next occurrence for recurring job {JobId}, marking as completed",
                job.Id);
            job.Status = JobStatus.Completed;
            job.CompletedTime = DateTime.UtcNow;
        }

        job.TotalExecutions++;
        await _context.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>
    /// Calculate next occurrence based on simple recurrence type (fallback for when no cron expression).
    /// </summary>
    private static DateTime? CalculateNextOccurrence(RecurrenceType recurrenceType, DateTime fromTime)
    {
        return recurrenceType switch
        {
            RecurrenceType.Minutely => fromTime.AddMinutes(1),
            RecurrenceType.Hourly => fromTime.AddHours(1),
            RecurrenceType.Daily => fromTime.AddDays(1),
            RecurrenceType.Weekly => fromTime.AddDays(7),
            RecurrenceType.Monthly => fromTime.AddMonths(1),
            RecurrenceType.Yearly => fromTime.AddYears(1),
            RecurrenceType.Custom => null, // Custom requires cron expression
            _ => null
        };
    }
}
