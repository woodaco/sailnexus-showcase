using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Execution lifecycle — start/complete/fail/retry. Carries the SignalR
/// hub context because <c>StartJobExecutionAsync</c> broadcasts
/// status-changed / execution-started events directly. (god-class split,
/// T-0688 — formerly in <c>ScheduleManager.JobCrud.cs</c>.)
/// </summary>
public class ScheduleJobExecutionManager : IScheduleJobExecutionManager
{
    private const int MAX_RUNNING_EXECUTION_MINUTES = 15;

    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleService _scheduleService;
    private readonly SailboatNexusContext _context;
    private readonly IHubContext<SchedulingHub> _schedulingHubContext;
    private readonly ILogger<ScheduleJobExecutionManager> _logger;

    public ScheduleJobExecutionManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleService scheduleService,
        SailboatNexusContext context,
        IHubContext<SchedulingHub> schedulingHubContext,
        ILogger<ScheduleJobExecutionManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _scheduleService = scheduleService;
        _context = context;
        _schedulingHubContext = schedulingHubContext;
        _logger = logger;
    }

    public async Task<IEnumerable<ScheduledJobExecutionDto>> GetJobExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting executions for job {JobId}", scheduledJobId);
        var executions = await _scheduleRepository.GetJobExecutionsAsync(scheduledJobId);
        return executions.Select(ScheduleMapping.MapExecutionToDto);
    }

    public async Task<IEnumerable<ScheduledJobExecutionDto>> GetAllExecutionsAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting all executions with limit {Limit}", limit);

        // Single query instead of N+1: fetch all executions directly, sorted and limited
        var allExecutions = await _context.ScheduledJobExecutions
            .OrderByDescending(e => e.StartedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return allExecutions.Select(ScheduleMapping.MapExecutionToDto);
    }

    public async Task<ScheduledJobExecutionDto> StartJobExecutionAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting manual execution for job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null)
        {
            throw new ArgumentException("Scheduled job not found");
        }

        // Check if already running to prevent duplicate executions
        var existingExecutions = await _scheduleRepository.GetJobExecutionsAsync(scheduledJobId);
        var runningExecutions = existingExecutions.Where(e => e.Status == JobStatus.Running).ToList();

        if (runningExecutions.Any())
        {
            // Check if any running executions are stale (running too long)
            var staleThreshold = DateTime.UtcNow.AddMinutes(-MAX_RUNNING_EXECUTION_MINUTES);
            var staleExecutions = runningExecutions.Where(e => e.StartedAt < staleThreshold).ToList();
            var activeExecutions = runningExecutions.Except(staleExecutions).ToList();

            // Mark stale executions as failed
            foreach (var staleExecution in staleExecutions)
            {
                _logger.LogWarning("Marking stale execution {ExecutionId} as failed (started at {StartedAt})",
                    staleExecution.Id, staleExecution.StartedAt);
                staleExecution.Status = JobStatus.Failed;
                staleExecution.CompletedAt = DateTime.UtcNow;
                staleExecution.ErrorMessage = $"Execution marked as stale - was running for over {MAX_RUNNING_EXECUTION_MINUTES} minutes without completion";
                await _scheduleRepository.UpdateJobExecutionAsync(staleExecution);
            }

            // If there are still active (non-stale) executions, prevent new execution
            if (activeExecutions.Any())
            {
                var activeExecution = activeExecutions.First();
                var runningFor = DateTime.UtcNow - activeExecution.StartedAt;
                throw new InvalidOperationException(
                    $"Job is already running (execution {activeExecution.Id} started {runningFor.TotalMinutes:F0} minutes ago)");
            }
        }

        // Capture old status for SignalR notification
        var oldStatus = job.Status;

        // Create execution record
        var execution = new ScheduledJobExecution
        {
            ScheduledJobId = scheduledJobId,
            Status = JobStatus.Running,
            StartedAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow
        };
        var createdExecution = await _scheduleRepository.CreateJobExecutionAsync(execution);

        // Update job status
        job.Status = JobStatus.Running;
        job.StartedTime = DateTime.UtcNow;
        job.TotalExecutions++;
        await _scheduleRepository.UpdateAsync(job);

        // Send SignalR notification that job execution has started
        try
        {
            _logger.LogInformation("Sending SignalR notifications for job {JobId} execution start (oldStatus={OldStatus}, newStatus=Running)",
                scheduledJobId, oldStatus);
            await _schedulingHubContext.NotifyJobStatusChanged(scheduledJobId, oldStatus, JobStatus.Running, "Job execution started manually");
            await _schedulingHubContext.NotifyJobExecutionStarted(scheduledJobId, createdExecution.Id);
            _logger.LogInformation("Successfully sent SignalR notifications for job {JobId} execution start", scheduledJobId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send SignalR notification for job {JobId} start", scheduledJobId);
        }

        // Enqueue through Hangfire so the job is properly tracked in the Hangfire dashboard
        // ScheduledJobExecutor.ExecuteJobAsync will do the actual work inline (awaited by Hangfire)
        var hangfireJobId = await _scheduleService.TriggerImmediateExecution(scheduledJobId, createdExecution.Id);

        if (!string.IsNullOrEmpty(hangfireJobId))
        {
            // Store the Hangfire job ID so we can cancel it later if needed
            job.HangfireJobId = hangfireJobId;
            await _scheduleRepository.UpdateAsync(job);
            _logger.LogInformation("Enqueued job {JobId} via Hangfire (HangfireJobId: {HangfireJobId}), ExecutionId: {ExecutionId}",
                scheduledJobId, hangfireJobId, createdExecution.Id);
        }
        else
        {
            _logger.LogWarning("Failed to enqueue job {JobId} via Hangfire - execution {ExecutionId} may not be tracked",
                scheduledJobId, createdExecution.Id);
        }

        return ScheduleMapping.MapExecutionToDto(createdExecution);
    }

    public async Task CompleteJobExecutionAsync(int executionId, string? result = null, double? dataQualityScore = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Completing execution {ExecutionId}", executionId);

        var execution = await _scheduleRepository.GetJobExecutionAsync(executionId);
        if (execution == null)
        {
            throw new ArgumentException("Job execution not found");
        }

        execution.Status = JobStatus.Completed;
        execution.CompletedAt = DateTime.UtcNow;
        execution.Result = result;
        execution.DataQualityScore = dataQualityScore;
        execution.CompletionPercentage = 100;

        await _scheduleRepository.UpdateJobExecutionAsync(execution);

        // Update the parent job if needed
        var job = await _scheduleRepository.GetByIdAsync(execution.ScheduledJobId);
        if (job != null && job.RecurrenceType == RecurrenceType.None)
        {
            job.Status = JobStatus.Completed;
            job.LastRunTime = execution.CompletedAt;
            job.SuccessCount++;

            await _scheduleRepository.UpdateAsync(job);
        }
        else if (job?.RecurrenceType != RecurrenceType.None)
        {
            // Schedule next occurrence for recurring jobs
            var nextRunTime = await _scheduleEngine.CalculateNextExecutionTimeAsync(job);
            if (nextRunTime.HasValue)
            {
                await _scheduleService.ScheduleJobAsync(job.Id, nextRunTime.Value);
            }
        }

        _logger.LogInformation("Completed execution {ExecutionId} with result length {ResultLength}",
            executionId, result?.Length ?? 0);
    }

    public async Task FailJobExecutionAsync(int executionId, string errorMessage, double? completionPercentage = null, CancellationToken cancellationToken = default)
    {
        _logger.LogWarning("Failing execution {ExecutionId}: {ErrorMessage}", executionId, errorMessage);

        var execution = await _scheduleRepository.GetJobExecutionAsync(executionId);
        if (execution == null)
        {
            throw new ArgumentException("Job execution not found");
        }

        execution.Status = JobStatus.Failed;
        execution.CompletedAt = DateTime.UtcNow;
        execution.ErrorMessage = errorMessage;
        execution.CompletionPercentage = completionPercentage ?? execution.CompletionPercentage;

        await _scheduleRepository.UpdateJobExecutionAsync(execution);

        // Update the parent job
        var job = await _scheduleRepository.GetByIdAsync(execution.ScheduledJobId);
        if (job != null)
        {
            job.LastRunTime = execution.CompletedAt;
            job.FailureCount++;

            // Check if we should retry
            var shouldRetry = await _scheduleEngine.ShouldRetryJobAsync(job, execution);
            if (shouldRetry && job.RetryCount < job.MaxRetries)
            {
                job.RetryCount++;
                var retryTime = await _scheduleEngine.CalculateRetryTimeAsync(job, job.RetryCount);
                await _scheduleService.ScheduleJobAsync(job.Id, retryTime);

                _logger.LogInformation("Scheduled retry {RetryCount} for job {JobId} at {RetryTime}",
                    job.RetryCount, job.Id, retryTime);
            }
            else
            {
                job.Status = JobStatus.Failed;
                _logger.LogWarning("Job {JobId} failed after {RetryCount} retries", job.Id, job.RetryCount);
            }

            await _scheduleRepository.UpdateAsync(job);
        }
    }

    public async Task<bool> CanRetryJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null) return false;

        var executions = await _scheduleRepository.GetJobExecutionsAsync(scheduledJobId);
        var lastExecution = executions.MaxBy(e => e.CreatedDate);

        if (lastExecution == null) return false;

        return await _scheduleEngine.ShouldRetryJobAsync(job, lastExecution);
    }

    public async Task<ScheduledJobDto> RetryJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrying job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null)
        {
            throw new ArgumentException("Scheduled job not found");
        }

        if (!await CanRetryJobAsync(scheduledJobId, cancellationToken))
        {
            throw new InvalidOperationException("Job cannot be retried at this time");
        }

        job.RetryCount++;
        job.Status = JobStatus.Draft;

        var retryTime = await _scheduleEngine.CalculateRetryTimeAsync(job, job.RetryCount);

        await _scheduleRepository.UpdateAsync(job);
        await _scheduleService.ScheduleJobAsync(job.Id, retryTime);

        _logger.LogInformation("Scheduled retry {RetryCount} for job {JobId} at {RetryTime}",
            job.RetryCount, job.Id, retryTime);

        return ScheduleMapping.MapJobToDto(job);
    }
}
