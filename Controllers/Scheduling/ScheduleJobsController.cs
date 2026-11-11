using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Scheduled-job CRUD + lifecycle + execution tracking. Owns every
/// <c>/api/admin/schedule/jobs/...</c> and <c>/api/admin/schedule/executions/...</c>
/// endpoint that is not bulk, conflict, template, analytics, reporting,
/// cron, or maintenance specific (those live in their own controllers).
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleJobsController : ControllerBase
{
    private readonly IScheduleJobCrudManager _jobCrudManager;
    private readonly IScheduleJobQueryManager _jobQueryManager;
    private readonly IScheduleJobExecutionManager _jobExecutionManager;
    private readonly IScheduleJobControlManager _jobControlManager;
    private readonly ILogger<ScheduleJobsController> _logger;

    public ScheduleJobsController(
        IScheduleJobCrudManager jobCrudManager,
        IScheduleJobQueryManager jobQueryManager,
        IScheduleJobExecutionManager jobExecutionManager,
        IScheduleJobControlManager jobControlManager,
        ILogger<ScheduleJobsController> logger)
    {
        _jobCrudManager = jobCrudManager;
        _jobQueryManager = jobQueryManager;
        _jobExecutionManager = jobExecutionManager;
        _jobControlManager = jobControlManager;
        _logger = logger;
    }

    [HttpGet("scrapers")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperConfiguration>>>> GetScrapers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var scrapers = await _jobQueryManager.GetScrapersAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScraperConfiguration>>.Ok(scrapers.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scrapers");
            return StatusCode(500, ApiResponse<PagedResult<ScraperConfiguration>>.InternalError("An error occurred while retrieving scrapers."));
        }
    }

    [HttpGet("jobs")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetScheduledJobsAdvanced(
        [FromQuery] int? userId = null,
        [FromQuery] JobStatus? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] JobPriority? priority = null,
        [FromQuery] int? scraperId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IEnumerable<ScheduledJobDto> jobs;

            if (scraperId.HasValue)
            {
                jobs = await _jobQueryManager.GetJobsByScraperAsync(scraperId.Value, cancellationToken);
            }
            else if (priority.HasValue)
            {
                jobs = await _jobQueryManager.GetJobsByPriorityAsync(priority.Value, cancellationToken);
            }
            else if (fromDate.HasValue || toDate.HasValue)
            {
                var start = fromDate ?? DateTime.UtcNow.AddDays(-30);
                var end = toDate ?? DateTime.UtcNow;
                jobs = await _jobQueryManager.GetJobsByDateRangeAsync(start, end, cancellationToken);
            }
            else
            {
                jobs = await _jobCrudManager.GetScheduledJobsAsync(userId, status, fromDate, toDate, cancellationToken);
            }

            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(jobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduled jobs with advanced filtering");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving scheduled jobs.", "JOBS_FAILED"));
        }
    }

    [HttpPost("jobs")]
    public async Task<ActionResult<ApiResponse<ScheduledJobDto>>> CreateScheduledJobAdvanced([FromBody] ScheduledJobCreateDto createDto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var createdJob = await _jobCrudManager.CreateScheduledJobAsync(createDto, cancellationToken);
            return CreatedAtAction(nameof(GetScheduledJobById), new { id = createdJob.Id }, ApiResponse<ScheduledJobDto>.Ok(createdJob));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ScheduledJobDto>.ValidationError(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<ScheduledJobDto>.Conflict(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating advanced scheduled job");
            return StatusCode(500, ApiResponse<ScheduledJobDto>.InternalError("An error occurred while creating the scheduled job."));
        }
    }

    [HttpPut("jobs/{id}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateScheduledJobAdvanced(int id, [FromBody] ScheduledJobUpdateDto updateDto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _jobCrudManager.UpdateScheduledJobAsync(id, updateDto, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<object>.Conflict(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating advanced scheduled job {JobId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while updating the scheduled job."));
        }
    }

    [HttpGet("jobs/{id:int}")]
    public async Task<ActionResult<ApiResponse<ScheduledJobDto>>> GetScheduledJobById(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var scheduledJob = await _jobCrudManager.GetScheduledJobAsync(id, cancellationToken);
            if (scheduledJob == null)
                return NotFound(ApiResponse<ScheduledJobDto>.NotFound($"Scheduled job {id} not found"));
            return Ok(ApiResponse<ScheduledJobDto>.Ok(scheduledJob));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScheduledJobDto>.NotFound($"Scheduled job {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduled job {JobId}", id);
            return StatusCode(500, ApiResponse<ScheduledJobDto>.InternalError("An error occurred while retrieving the scheduled job."));
        }
    }

    [HttpDelete("jobs/{id:int}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteScheduledJobEnhanced(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _jobCrudManager.DeleteScheduledJobAsync(id, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.NotFound($"Scheduled job {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting scheduled job {JobId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while deleting the scheduled job."));
        }
    }

    [HttpPost("jobs/{id:int}/start")]
    public async Task<ActionResult<ApiResponse<ScheduledJobExecutionDto>>> StartScheduledJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting scheduled job {JobId} via /start endpoint", id);
            var execution = await _jobExecutionManager.StartJobExecutionAsync(id, cancellationToken);
            return Ok(ApiResponse<ScheduledJobExecutionDto>.Ok(execution));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScheduledJobExecutionDto>.NotFound($"Scheduled job {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting scheduled job {JobId}", id);
            return StatusCode(500, ApiResponse<ScheduledJobExecutionDto>.InternalError("An error occurred while starting the scheduled job."));
        }
    }

    [HttpPost("jobs/{id:int}/pause")]
    public async Task<ActionResult<ApiResponse<bool>>> PauseScheduledJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var paused = await _jobControlManager.PauseJobAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(paused));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pausing job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while pausing the job."));
        }
    }

    [HttpPost("jobs/{id:int}/resume")]
    public async Task<ActionResult<ApiResponse<bool>>> ResumeScheduledJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resumed = await _jobControlManager.ResumeJobAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(resumed));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resuming job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while resuming the job."));
        }
    }

    [HttpPost("jobs/{id:int}/cancel")]
    public async Task<ActionResult<ApiResponse<bool>>> CancelScheduledJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cancelled = await _jobControlManager.CancelJobAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(cancelled));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while cancelling the job."));
        }
    }

    [HttpPost("executions/{executionId:int}/stop")]
    public async Task<ActionResult<ApiResponse<ScheduleJobMessageResponse>>> StopExecution(int executionId, [FromQuery] string? reason = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var stopped = await _jobControlManager.StopJobExecutionAsync(executionId, reason, cancellationToken);
            if (!stopped)
            {
                return NotFound(ApiResponse<ScheduleJobMessageResponse>.NotFound($"Execution {executionId} not found or not running"));
            }
            return Ok(ApiResponse<ScheduleJobMessageResponse>.Ok(new ScheduleJobMessageResponse("Execution stopped successfully")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping execution {ExecutionId}", executionId);
            return StatusCode(500, ApiResponse<ScheduleJobMessageResponse>.InternalError("An error occurred while stopping the execution."));
        }
    }

    [HttpPost("jobs/{id:int}/clear-stale")]
    public async Task<ActionResult<ApiResponse<ClearStaleExecutionsResponse>>> ClearStaleExecutions(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var clearedCount = await _jobControlManager.ClearStaleExecutionsAsync(id, cancellationToken);
            return Ok(ApiResponse<ClearStaleExecutionsResponse>.Ok(new ClearStaleExecutionsResponse(clearedCount, $"Cleared {clearedCount} stale executions")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing stale executions for job {JobId}", id);
            return StatusCode(500, ApiResponse<ClearStaleExecutionsResponse>.InternalError("An error occurred while clearing stale executions."));
        }
    }

    [HttpPost("jobs/reset-stuck")]
    public async Task<ActionResult<ApiResponse<ResetStuckJobsResponse>>> ResetAllStuckJobs(CancellationToken cancellationToken = default)
    {
        try
        {
            var resetCount = await _jobControlManager.ResetAllStuckJobsAsync(cancellationToken);
            return Ok(ApiResponse<ResetStuckJobsResponse>.Ok(new ResetStuckJobsResponse(resetCount, $"Reset {resetCount} stuck jobs to Scheduled status")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting stuck jobs");
            return StatusCode(500, ApiResponse<ResetStuckJobsResponse>.InternalError("An error occurred while resetting stuck jobs."));
        }
    }

    [HttpPost("jobs/{id:int}/retry")]
    public async Task<ActionResult<ApiResponse<ScheduledJobDto>>> RetryScheduledJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var retriedJob = await _jobExecutionManager.RetryJobAsync(id, cancellationToken);
            return Ok(ApiResponse<ScheduledJobDto>.Ok(retriedJob));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScheduledJobDto>.NotFound($"Scheduled job {id} not found"));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<ScheduledJobDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrying job {JobId}", id);
            return StatusCode(500, ApiResponse<ScheduledJobDto>.InternalError("An error occurred while retrying the job."));
        }
    }

    [HttpGet("jobs/recurring")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetRecurringJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var recurringJobs = await _jobQueryManager.GetRecurringJobsAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(recurringJobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recurring jobs");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving recurring jobs."));
        }
    }

    [HttpGet("jobs/overdue")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetOverdueJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var overdueJobs = await _jobQueryManager.GetOverdueJobsAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(overdueJobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting overdue jobs");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving overdue jobs."));
        }
    }

    [HttpGet("jobs/user/{userId}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetJobsByUser(int userId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userJobs = await _jobQueryManager.GetJobsByUserAsync(userId, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(userJobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting jobs for user {UserId}", userId);
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving user jobs."));
        }
    }

    [HttpGet("executions")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobExecutionDto>>>> GetAllExecutions(
        [FromQuery] int? jobId = null,
        [FromQuery] int limit = 100,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            IEnumerable<ScheduledJobExecutionDto> executions;
            if (jobId.HasValue)
            {
                executions = await _jobExecutionManager.GetJobExecutionsAsync(jobId.Value, cancellationToken);
            }
            else
            {
                executions = await _jobExecutionManager.GetAllExecutionsAsync(limit, cancellationToken);
            }
            return Ok(ApiResponse<PagedResult<ScheduledJobExecutionDto>>.Ok(executions.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting executions");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobExecutionDto>>.InternalError("An error occurred while retrieving executions."));
        }
    }

    [HttpGet("jobs/{id:int}/executions")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobExecutionDto>>>> GetJobExecutions(
        int id,
        [FromQuery] int? limit = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var executions = await _jobExecutionManager.GetJobExecutionsAsync(id, cancellationToken);
            if (limit.HasValue)
            {
                executions = executions.Take(limit.Value);
            }
            return Ok(ApiResponse<PagedResult<ScheduledJobExecutionDto>>.Ok(executions.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting executions for job {JobId}", id);
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobExecutionDto>>.InternalError("An error occurred while retrieving job executions."));
        }
    }

    [HttpPost("executions/{executionId}/complete")]
    public async Task<ActionResult<ApiResponse<object>>> CompleteJobExecution(int executionId,
        [FromBody] CompleteExecutionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _jobExecutionManager.CompleteJobExecutionAsync(executionId, request.Result, request.DataQualityScore, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.NotFound($"Execution {executionId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error completing execution {ExecutionId}", executionId);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while completing the job execution."));
        }
    }

    [HttpPost("executions/{executionId}/fail")]
    public async Task<ActionResult<ApiResponse<object>>> FailJobExecution(int executionId,
        [FromBody] FailExecutionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _jobExecutionManager.FailJobExecutionAsync(executionId, request.ErrorMessage, request.CompletionPercentage, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.NotFound($"Execution {executionId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error failing execution {ExecutionId}", executionId);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while failing the job execution."));
        }
    }

    [HttpGet("jobs/{id:int}/can-retry")]
    public async Task<ActionResult<ApiResponse<bool>>> CanRetryJob(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canRetry = await _jobExecutionManager.CanRetryJobAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(canRetry));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking retry status for job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while checking retry status."));
        }
    }
}

public record ScheduleJobMessageResponse(string Message);
public record ClearStaleExecutionsResponse(int ClearedCount, string Message);
public record ResetStuckJobsResponse(int ResetCount, string Message);
