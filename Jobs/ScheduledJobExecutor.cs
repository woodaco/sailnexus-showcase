using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using SailNexus.Services.Scheduling;

namespace SailNexus.Jobs;

/// <summary>
/// Hangfire job executor for scheduled jobs.
/// This class is instantiated by Hangfire and executes the job work inline,
/// so Hangfire properly tracks the job as running until completion.
/// </summary>
public class ScheduledJobExecutor
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleExecutionService _executionService;
    private readonly IScheduleService _scheduleService;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly SailboatNexusContext _context;
    private readonly IHubContext<SchedulingHub> _schedulingHubContext;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<ScheduledJobExecutor> _logger;

    public ScheduledJobExecutor(
        IScheduleRepository scheduleRepository,
        IScheduleExecutionService executionService,
        IScheduleService scheduleService,
        IScheduleEngine scheduleEngine,
        SailboatNexusContext context,
        IHubContext<SchedulingHub> schedulingHubContext,
        IDatabaseConfigurationProvider configProvider,
        ILogger<ScheduledJobExecutor> logger)
    {
        _scheduleRepository = scheduleRepository;
        _executionService = executionService;
        _scheduleService = scheduleService;
        _scheduleEngine = scheduleEngine;
        _context = context;
        _schedulingHubContext = schedulingHubContext;
        _configProvider = configProvider;
        _logger = logger;
    }

    /// <summary>
    /// Execute a scheduled job by ID. This is called by Hangfire when a job is due for execution.
    /// If executionId is provided (from manual trigger via StartJobExecutionAsync), uses that existing
    /// execution record. Otherwise creates a new one (for poller/recurring triggers).
    /// The work is done inline so Hangfire properly tracks the job duration and status.
    /// </summary>
    public async Task ExecuteJobAsync(int jobId, int? executionId)
    {
        _logger.LogInformation("ScheduledJobExecutor: Starting execution of job {JobId}, ExecutionId: {ExecutionId}",
            jobId, executionId);

        var job = await _scheduleRepository.GetByIdAsync(jobId);
        if (job == null)
        {
            _logger.LogError("ScheduledJobExecutor: Job {JobId} not found", jobId);
            throw new ArgumentException($"Scheduled job {jobId} not found");
        }

        ScheduledJobExecution execution;
        JobStatus oldStatus = job.Status;

        if (executionId.HasValue)
        {
            // Use existing execution record (created by StartJobExecutionAsync for manual triggers)
            var existingExecution = await _scheduleRepository.GetJobExecutionAsync(executionId.Value);
            if (existingExecution == null)
            {
                _logger.LogError("ScheduledJobExecutor: Execution {ExecutionId} not found for job {JobId}", executionId.Value, jobId);
                throw new ArgumentException($"Execution {executionId.Value} not found");
            }
            execution = existingExecution;
        }
        else
        {
            // No pre-created execution (poller/recurring path) - check for duplicates and create one
            var existingExecutions = await _scheduleRepository.GetJobExecutionsAsync(jobId);
            var runningExecutions = existingExecutions.Where(e => e.Status == JobStatus.Running).ToList();

            if (runningExecutions.Any())
            {
                // Get configurable stale threshold from database
                var jobConfig = await _configProvider.GetJobExecutionConfigurationAsync();
                var maxRunningMinutes = jobConfig.MaxRunningExecutionMinutes;

                var staleThreshold = DateTime.UtcNow.AddMinutes(-maxRunningMinutes);
                var staleExecutions = runningExecutions.Where(e => e.StartedAt < staleThreshold).ToList();
                var activeExecutions = runningExecutions.Except(staleExecutions).ToList();

                foreach (var staleExecution in staleExecutions)
                {
                    _logger.LogWarning("Marking stale execution {ExecutionId} as failed (started at {StartedAt})",
                        staleExecution.Id, staleExecution.StartedAt);
                    staleExecution.Status = JobStatus.Failed;
                    staleExecution.CompletedAt = DateTime.UtcNow;
                    staleExecution.ErrorMessage = $"Execution marked as stale - was running for over {maxRunningMinutes} minutes without completion";
                    await _scheduleRepository.UpdateJobExecutionAsync(staleExecution);
                }

                if (activeExecutions.Any())
                {
                    var activeExecution = activeExecutions.First();
                    var runningFor = DateTime.UtcNow - activeExecution.StartedAt;
                    _logger.LogWarning("ScheduledJobExecutor: Job {JobId} already has active execution {ExecutionId} (running for {Minutes:F0} min), skipping",
                        jobId, activeExecution.Id, runningFor.TotalMinutes);
                    return;
                }
            }

            // Create new execution record
            execution = new ScheduledJobExecution
            {
                ScheduledJobId = jobId,
                Status = JobStatus.Running,
                StartedAt = DateTime.UtcNow,
                CreatedDate = DateTime.UtcNow
            };
            execution = await _scheduleRepository.CreateJobExecutionAsync(execution);

            // Update job status to Running
            // Note: TotalExecutions is incremented by ScheduledJobPollerJob after completion
            // to avoid double-counting when both execution paths run
            job.Status = JobStatus.Running;
            job.StartedTime = DateTime.UtcNow;
            await _scheduleRepository.UpdateAsync(job);

            // Send SignalR notification that job execution has started
            try
            {
                await _schedulingHubContext.NotifyJobStatusChanged(jobId, oldStatus, JobStatus.Running, "Job execution started");
                await _schedulingHubContext.NotifyJobExecutionStarted(jobId, execution.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send SignalR notification for job {JobId} start", jobId);
            }
        }

        // Execute the actual work inline - Hangfire will track this as running until we return
        bool success = false;
        string? errorMessage = null;

        try
        {
            // Load scraper configuration if needed
            Models.Scrapers.ScraperConfiguration? scraperConfig = null;
            if (job.ScraperConfigurationId.HasValue && job.ScraperConfigurationId > 0)
            {
                scraperConfig = await _context.ScraperConfigurations
                    .FirstOrDefaultAsync(sc => sc.Id == job.ScraperConfigurationId);
            }

            // Execute through the execution service (handles both system and scraper jobs)
            var result = await _executionService.ExecuteJobAsync(job, scraperConfig);
            success = result.Success;
            errorMessage = result.ErrorMessage;

            _logger.LogInformation("ScheduledJobExecutor: Job {JobId} execution completed with success={Success}", jobId, success);
        }
        catch (Exception ex)
        {
            success = false;
            errorMessage = ex.Message;
            _logger.LogError(ex, "ScheduledJobExecutor: Error during job {JobId} execution", jobId);
        }

        // Update execution record
        try
        {
            var newStatus = success ? JobStatus.Completed : JobStatus.Failed;

            execution.Status = newStatus;
            execution.CompletedAt = DateTime.UtcNow;
            execution.DurationSeconds = (DateTime.UtcNow - execution.StartedAt).TotalSeconds;
            if (!success) execution.ErrorMessage = errorMessage;
            await _scheduleRepository.UpdateJobExecutionAsync(execution);

            // Re-fetch job to avoid stale state
            var jobToUpdate = await _scheduleRepository.GetByIdAsync(jobId);
            if (jobToUpdate != null)
            {
                jobToUpdate.Status = newStatus;
                jobToUpdate.CompletedTime = DateTime.UtcNow;
                jobToUpdate.LastRunTime = DateTime.UtcNow;
                jobToUpdate.HangfireJobId = null; // Clear since job is done
                jobToUpdate.TotalExecutions++;
                if (success)
                {
                    jobToUpdate.SuccessCount++;
                    jobToUpdate.TotalSuccessfulExecutions++;
                    jobToUpdate.LastSuccessTime = DateTime.UtcNow;
                }
                else
                {
                    jobToUpdate.FailureCount++;
                    jobToUpdate.TotalFailedExecutions++;
                    jobToUpdate.LastFailureTime = DateTime.UtcNow;
                    jobToUpdate.LastErrorMessage = errorMessage;
                    jobToUpdate.LastErrorTime = DateTime.UtcNow;
                }
                await _scheduleRepository.UpdateAsync(jobToUpdate);

                // Handle recurring job rescheduling
                if (jobToUpdate.RecurrenceType != RecurrenceType.None && success)
                {
                    try
                    {
                        var nextRunTime = await _scheduleEngine.CalculateNextExecutionTimeAsync(jobToUpdate);
                        if (nextRunTime.HasValue)
                        {
                            await _scheduleService.ScheduleJobAsync(jobToUpdate.Id, nextRunTime.Value);
                            _logger.LogInformation("Rescheduled recurring job {JobId} for next execution at {NextRunTime}",
                                jobId, nextRunTime.Value);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to reschedule recurring job {JobId}", jobId);
                    }
                }
            }

            // Send SignalR completion notification
            try
            {
                await _schedulingHubContext.NotifyJobStatusChanged(jobId, JobStatus.Running, newStatus,
                    success ? "Job completed successfully" : $"Job failed: {errorMessage}");
                await _schedulingHubContext.NotifyJobExecutionCompleted(jobId, execution.Id, success,
                    success ? "Execution completed" : errorMessage);
            }
            catch (Exception hubEx)
            {
                _logger.LogWarning(hubEx, "Failed to send SignalR notification for job {JobId} completion", jobId);
            }
        }
        catch (Exception updateEx)
        {
            _logger.LogError(updateEx, "Failed to update execution/job status for job {JobId}", jobId);
        }

        // If the job failed, throw so Hangfire can handle retry logic
        if (!success)
        {
            throw new InvalidOperationException($"Job {jobId} execution failed: {errorMessage}");
        }
    }
}
