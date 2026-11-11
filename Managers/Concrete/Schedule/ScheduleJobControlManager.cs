using Microsoft.AspNetCore.SignalR;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Pause/resume/cancel/stop controls for jobs and executions, plus the
/// global success-rate recalc (god-class split, T-0688 — formerly
/// <c>ScheduleManager.JobControl.cs</c> and
/// <c>ScheduleManager.Maintenance.cs</c>'s
/// <c>RecalculateSuccessRatesAsync</c>). Carries the SignalR hub context
/// because <c>StopJobExecutionAsync</c> broadcasts status-changed events
/// directly — same broadcast the god class made.
/// </summary>
public class ScheduleJobControlManager : IScheduleJobControlManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleService _scheduleService;
    private readonly IHubContext<SchedulingHub> _schedulingHubContext;
    private readonly ILogger<ScheduleJobControlManager> _logger;

    public ScheduleJobControlManager(
        IScheduleRepository scheduleRepository,
        IScheduleService scheduleService,
        IHubContext<SchedulingHub> schedulingHubContext,
        ILogger<ScheduleJobControlManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleService = scheduleService;
        _schedulingHubContext = schedulingHubContext;
        _logger = logger;
    }

    public async Task<bool> PauseJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Pausing job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null) return false;

        job.Status = JobStatus.Paused;
        await _scheduleRepository.UpdateAsync(job);

        // Pause in service using stored Hangfire job ID
        await _scheduleService.PauseScheduledJobAsync(job.HangfireJobId);

        _logger.LogInformation("Paused job {JobId}", scheduledJobId);
        return true;
    }

    public async Task<bool> ResumeJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Resuming job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null || job.Status != JobStatus.Paused) return false;

        job.Status = JobStatus.Draft;
        await _scheduleRepository.UpdateAsync(job);

        // Resume in service
        await _scheduleService.ResumeScheduledJobAsync(scheduledJobId);

        _logger.LogInformation("Resumed job {JobId}", scheduledJobId);
        return true;
    }

    public async Task<bool> CancelJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Cancelling job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null) return false;

        job.Status = JobStatus.Cancelled;
        await _scheduleRepository.UpdateAsync(job);

        // Cancel in service using stored Hangfire job ID
        await _scheduleService.CancelScheduledJobAsync(job.HangfireJobId);

        _logger.LogInformation("Cancelled job {JobId}", scheduledJobId);
        return true;
    }

    public async Task<bool> StopJobExecutionAsync(int executionId, string? reason = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Stopping execution {ExecutionId}, reason: {Reason}", executionId, reason ?? "User requested");

        // Get the execution record
        var execution = await _scheduleRepository.GetJobExecutionAsync(executionId);

        if (execution == null)
        {
            _logger.LogWarning("Execution {ExecutionId} not found", executionId);
            return false;
        }

        if (execution.Status != JobStatus.Running && execution.Status != JobStatus.Pending)
        {
            _logger.LogWarning("Execution {ExecutionId} is not running (status: {Status})", executionId, execution.Status);
            return false;
        }

        // Mark execution as cancelled/stopped
        execution.Status = JobStatus.Cancelled;
        execution.CompletedAt = DateTime.UtcNow;
        execution.ErrorMessage = reason ?? "Stopped by user";
        await _scheduleRepository.UpdateJobExecutionAsync(execution);

        // Update the job status back to Scheduled if it was Running
        var job = await _scheduleRepository.GetByIdAsync(execution.ScheduledJobId);
        if (job != null && job.Status == JobStatus.Running)
        {
            var oldStatus = job.Status;
            job.Status = JobStatus.Scheduled;
            await _scheduleRepository.UpdateAsync(job);

            // Send SignalR notification
            await _schedulingHubContext.NotifyJobStatusChanged(
                execution.ScheduledJobId, oldStatus, JobStatus.Cancelled,
                reason ?? "Execution stopped by user");
        }

        _logger.LogInformation("Stopped execution {ExecutionId} for job {JobId}", executionId, execution.ScheduledJobId);
        return true;
    }

    public async Task<int> ClearStaleExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Clearing stale executions for job {JobId}", scheduledJobId);

        var executions = await _scheduleRepository.GetJobExecutionsAsync(scheduledJobId);
        var runningExecutions = executions.Where(e => e.Status == JobStatus.Running).ToList();

        int cleared = 0;
        foreach (var execution in runningExecutions)
        {
            execution.Status = JobStatus.Failed;
            execution.CompletedAt = DateTime.UtcNow;
            execution.ErrorMessage = "Cleared as stale execution (job was stuck in running state)";
            await _scheduleRepository.UpdateJobExecutionAsync(execution);
            cleared++;

            _logger.LogWarning("Cleared stale execution {ExecutionId} (started at {StartedAt})",
                execution.Id, execution.StartedAt);
        }

        // ALWAYS reset job status if it was Running (even if no executions were cleared)
        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job != null && job.Status == JobStatus.Running)
        {
            job.Status = JobStatus.Scheduled;
            job.StartedTime = null; // Clear invalid started time
            job.TotalFailedExecutions += cleared;
            await _scheduleRepository.UpdateAsync(job);
            _logger.LogInformation("Reset job {JobId} from Running to Scheduled", scheduledJobId);
        }

        _logger.LogInformation("Cleared {Count} stale executions for job {JobId}", cleared, scheduledJobId);
        return cleared;
    }

    public async Task<int> ResetAllStuckJobsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Resetting ALL jobs stuck in Running state");

        var allJobs = await _scheduleRepository.GetAllAsync();
        var stuckJobs = allJobs.Where(j => j.Status == JobStatus.Running).ToList();

        int resetCount = 0;
        foreach (var job in stuckJobs)
        {
            // Check if there are any genuinely running executions (started within last hour)
            var executions = await _scheduleRepository.GetJobExecutionsAsync(job.Id);
            var recentRunningExecution = executions
                .FirstOrDefault(e => e.Status == JobStatus.Running && e.StartedAt > DateTime.UtcNow.AddHours(-1));

            if (recentRunningExecution != null)
            {
                _logger.LogDebug("Job {JobId} has a recent running execution, skipping reset", job.Id);
                continue;
            }

            // Mark any stale running executions as failed
            var staleRunningExecutions = executions.Where(e => e.Status == JobStatus.Running).ToList();
            foreach (var exec in staleRunningExecutions)
            {
                exec.Status = JobStatus.Failed;
                exec.CompletedAt = DateTime.UtcNow;
                exec.ErrorMessage = "Auto-cleaned: Execution was stuck in running state";
                await _scheduleRepository.UpdateJobExecutionAsync(exec);
            }

            // Reset the job
            job.Status = JobStatus.Scheduled;
            job.StartedTime = null;
            await _scheduleRepository.UpdateAsync(job);

            _logger.LogWarning("Reset stuck job {JobId} ({JobName}) from Running to Scheduled",
                job.Id, job.JobName);
            resetCount++;
        }

        _logger.LogInformation("Reset {Count} stuck jobs to Scheduled status", resetCount);
        return resetCount;
    }

    public async Task RecalculateSuccessRatesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Recalculating success rates for all jobs");

        await _scheduleRepository.RecalculateJobStatisticsAsync();

        _logger.LogInformation("Completed success rate recalculation");
    }
}
