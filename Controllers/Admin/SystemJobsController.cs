using Hangfire;
using Hangfire.Storage;
using Hangfire.Storage.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Admin;
using SailNexus.DTOs.Common;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin controller for managing Hangfire background jobs. Moderators may look (the summary);
/// only Admin/SuperAdmin may trigger, retry or delete a job (S17 / FIND-070) — those verbs
/// fire or remove platform-wide recurring work (scrapes, billing reconcile, cleanup).
/// </summary>
[ApiController]
[Route("api/admin/system-jobs")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class SystemJobsController : ControllerBase
{
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<SystemJobsController> _logger;

    public SystemJobsController(
        IRecurringJobManager recurringJobManager,
        IBackgroundJobClient backgroundJobClient,
        ILogger<SystemJobsController> logger)
    {
        _recurringJobManager = recurringJobManager;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
    }

    /// <summary>
    /// Get a summary of all system jobs
    /// </summary>
    [HttpGet("summary")]
    public ActionResult<ApiResponse<SystemJobsSummaryDto>> GetJobsSummary()
    {
        try
        {
            var storage = JobStorage.Current;
            if (storage is null)
            {
                return Ok(ApiResponse<SystemJobsSummaryDto>.Ok(new SystemJobsSummaryDto(), "Hangfire not available"));
            }

            var api = storage.GetMonitoringApi();
            var stats = api.GetStatistics();
            var summary = new SystemJobsSummaryDto
            {
                Enqueued = (int)stats.Enqueued,
                Processing = (int)stats.Processing,
                Scheduled = (int)stats.Scheduled,
                Succeeded = (int)stats.Succeeded,
                Failed = (int)stats.Failed,
            };

            // Get recent jobs
            var enqueuedJobs = SafeGetEnqueuedJobs(api);
            var processingJobs = SafeGetProcessingJobs(api);
            var scheduledJobs = SafeGetScheduledJobs(api);
            var failedJobs = SafeGetFailedJobs(api);

            summary.RecentJobs = enqueuedJobs
                .Concat(processingJobs)
                .Concat(scheduledJobs)
                .Concat(failedJobs)
                .Take(50)
                .ToList();

            // Get recurring jobs
            var recurringJobDtos = GetRecurringJobs(api);
            summary.RecurringJobs = recurringJobDtos;

            return Ok(ApiResponse<SystemJobsSummaryDto>.Ok(summary, "Jobs summary retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving jobs summary");
            return StatusCode(500, ApiResponse<SystemJobsSummaryDto>.Fail("Error retrieving jobs summary", "RETRIEVE_ERROR"));
        }
    }

    /// <summary>
    /// Trigger a recurring job to run immediately
    /// </summary>
    [HttpPost("trigger")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public ActionResult<ApiResponse<object>> TriggerJob([FromBody] TriggerJobRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.JobId))
            {
                return BadRequest(ApiResponse<object>.Fail("Job ID is required", "INVALID_REQUEST"));
            }

            // For recurring jobs, trigger them by ID
            // For enqueued/scheduled jobs, we can't directly trigger them,
            // but the ID format tells us if it's a recurring job
            _recurringJobManager.Trigger(request.JobId);

            _logger.LogInformation("Triggered job {JobId}", request.JobId);
            return Ok(ApiResponse<object>.Ok(new { jobId = request.JobId }, $"Job {request.JobId} triggered"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering job {JobId}", request.JobId);
            return StatusCode(500, ApiResponse<object>.Fail("Error triggering job", "TRIGGER_ERROR"));
        }
    }

    /// <summary>
    /// Retry (requeue) a failed background job.
    /// </summary>
    [HttpPost("{jobId}/retry")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public ActionResult<ApiResponse<object>> RetryJob(string jobId)
    {
        if (string.IsNullOrWhiteSpace(jobId))
        {
            return BadRequest(ApiResponse<object>.Fail("Job ID is required", "INVALID_REQUEST"));
        }

        try
        {
            var storage = JobStorage.Current;
            if (storage is null)
            {
                return Problem(
                    title: "Hangfire not available",
                    detail: "Job storage is not initialized.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            using var connection = storage.GetConnection();
            var jobData = connection.GetJobData(jobId);
            if (jobData is null)
            {
                return Problem(
                    title: "Job not found",
                    detail: $"No background job exists with ID '{jobId}'.",
                    statusCode: StatusCodes.Status404NotFound);
            }

            BackgroundJob.Requeue(jobId);

            _logger.LogInformation("Requeued job {JobId} (previous state: {State})", jobId, jobData.State);
            return Ok(ApiResponse<object>.Ok(new { jobId }, $"Job {jobId} requeued"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error requeuing job {JobId}", jobId);
            return StatusCode(500, ApiResponse<object>.Fail("Error requeuing job", "RETRY_ERROR"));
        }
    }

    /// <summary>
    /// Delete a job
    /// </summary>
    [HttpDelete("{jobId}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public ActionResult<ApiResponse<object>> DeleteJob(string jobId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                return BadRequest(ApiResponse<object>.Fail("Job ID is required", "INVALID_REQUEST"));
            }

            // Try to delete as a background job first
            bool deleted = _backgroundJobClient.Delete(jobId);

            if (!deleted)
            {
                // If it's a recurring job, remove it
                _recurringJobManager.RemoveIfExists(jobId);
            }

            _logger.LogInformation("Deleted job {JobId}", jobId);
            return Ok(ApiResponse<object>.Ok(new { jobId }, "Job deleted"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting job {JobId}", jobId);
            return StatusCode(500, ApiResponse<object>.Fail("Error deleting job", "DELETE_ERROR"));
        }
    }

    private List<SystemJobDto> SafeGetEnqueuedJobs(IMonitoringApi api)
    {
        try
        {
            var jobs = new List<SystemJobDto>();
            foreach (var queue in api.Queues())
            {
                var queueJobs = api.EnqueuedJobs(queue.Name, 0, 25);
                foreach (var kv in queueJobs)
                {
                    jobs.Add(new SystemJobDto
                    {
                        JobId = kv.Key,
                        Status = "Enqueued",
                        JobType = kv.Value?.Job?.Type?.Name ?? "Unknown",
                        Method = kv.Value?.Job?.Method?.Name ?? "Unknown",
                        Queue = queue.Name,
                        CreatedAt = kv.Value?.EnqueuedAt,
                    });
                }
            }
            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate Hangfire enqueued jobs; returning empty list");
            return new List<SystemJobDto>();
        }
    }

    private List<SystemJobDto> SafeGetProcessingJobs(IMonitoringApi api)
    {
        try
        {
            var jobs = new List<SystemJobDto>();
            var processingJobs = api.ProcessingJobs(0, 25);
            foreach (var kv in processingJobs)
            {
                jobs.Add(new SystemJobDto
                {
                    JobId = kv.Key,
                    Status = "Processing",
                    JobType = kv.Value?.Job?.Type?.Name ?? "Unknown",
                    Method = kv.Value?.Job?.Method?.Name ?? "Unknown",
                    StartedAt = kv.Value?.StartedAt,
                });
            }
            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate Hangfire processing jobs; returning empty list");
            return new List<SystemJobDto>();
        }
    }

    private List<SystemJobDto> SafeGetScheduledJobs(IMonitoringApi api)
    {
        try
        {
            var jobs = new List<SystemJobDto>();
            var scheduledJobs = api.ScheduledJobs(0, 25);
            foreach (var kv in scheduledJobs)
            {
                jobs.Add(new SystemJobDto
                {
                    JobId = kv.Key,
                    Status = "Scheduled",
                    JobType = kv.Value?.Job?.Type?.Name ?? "Unknown",
                    Method = kv.Value?.Job?.Method?.Name ?? "Unknown",
                    ScheduledFor = kv.Value?.EnqueueAt,
                });
            }
            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate Hangfire scheduled jobs; returning empty list");
            return new List<SystemJobDto>();
        }
    }

    private List<SystemJobDto> SafeGetFailedJobs(IMonitoringApi api)
    {
        try
        {
            var jobs = new List<SystemJobDto>();
            var failedJobs = api.FailedJobs(0, 25);
            foreach (var kv in failedJobs)
            {
                jobs.Add(new SystemJobDto
                {
                    JobId = kv.Key,
                    Status = "Failed",
                    JobType = kv.Value?.Job?.Type?.Name ?? "Unknown",
                    Method = kv.Value?.Job?.Method?.Name ?? "Unknown",
                    FailureCount = 1,
                    ExceptionType = kv.Value?.ExceptionType,
                    ExceptionMessage = kv.Value?.ExceptionMessage,
                    CompletedAt = kv.Value?.FailedAt,
                });
            }
            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate Hangfire failed jobs; returning empty list");
            return new List<SystemJobDto>();
        }
    }

    private List<SystemRecurringJobDto> GetRecurringJobs(IMonitoringApi api)
    {
        try
        {
            var jobs = new List<SystemRecurringJobDto>();
            var storage = JobStorage.Current;
            if (storage is null) return jobs;

            using var connection = storage.GetConnection();
            var recurringJobs = connection.GetRecurringJobs();

            foreach (var job in recurringJobs)
            {
                jobs.Add(new SystemRecurringJobDto
                {
                    Id = job.Id,
                    Method = job.Job?.Method?.Name ?? "Unknown",
                    CronExpression = job.Cron,
                    TimeZone = job.TimeZoneId,
                    LastExecution = job.LastExecution,
                    NextExecution = job.NextExecution,
                    LastJobStatus = job.LastJobState,
                    Queue = job.Queue ?? "default",
                });
            }
            return jobs;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enumerate Hangfire recurring jobs; returning empty list");
            return new List<SystemRecurringJobDto>();
        }
    }
}
