using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Bulk operations on scheduled jobs plus the schedule-wide
/// export/cleanup helpers that act over many jobs at once. Single-job
/// CRUD lives in <see cref="ScheduleJobsController"/>; long-running
/// maintenance flows live in <see cref="ScheduleMaintenanceController"/>.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleBulkController : ControllerBase
{
    private readonly IScheduleBulkManager _bulkManager;
    private readonly IScheduleHealthManager _healthManager;
    private readonly IScheduleMaintenanceManager _maintenanceManager;
    private readonly ILogger<ScheduleBulkController> _logger;

    public ScheduleBulkController(
        IScheduleBulkManager bulkManager,
        IScheduleHealthManager healthManager,
        IScheduleMaintenanceManager maintenanceManager,
        ILogger<ScheduleBulkController> logger)
    {
        _bulkManager = bulkManager;
        _healthManager = healthManager;
        _maintenanceManager = maintenanceManager;
        _logger = logger;
    }

    [HttpGet("jobs/requiring-attention")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetJobsRequiringAttention(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var jobs = await _healthManager.GetScheduledJobsRequiringAttentionAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(jobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting jobs requiring attention");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving jobs requiring attention."));
        }
    }

    [HttpPut("jobs/bulk-update")]
    public async Task<ActionResult<ApiResponse<object>>> BulkUpdateJobs([FromBody] BulkUpdateJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _bulkManager.BulkUpdateJobsAsync(request.JobIds, request.Status, request.Priority, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk updating jobs");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while bulk updating jobs."));
        }
    }

    [HttpDelete("jobs/bulk-delete")]
    public async Task<ActionResult<ApiResponse<object>>> BulkDeleteJobs([FromBody] BulkDeleteJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _bulkManager.BulkDeleteJobsAsync(request.JobIds, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk deleting jobs");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while bulk deleting jobs."));
        }
    }

    [HttpPut("jobs/bulk-reschedule")]
    public async Task<ActionResult<ApiResponse<object>>> BulkRescheduleJobs([FromBody] BulkRescheduleJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _bulkManager.BulkRescheduleJobsAsync(request.JobIds, request.Offset, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk rescheduling jobs");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while bulk rescheduling jobs."));
        }
    }

    [HttpPost("import/from-template/{templateId}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> ImportJobsFromTemplate(
        int templateId,
        [FromBody] ImportJobsRequest request,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var importedJobs = await _bulkManager.ImportJobsFromTemplateAsync(templateId, request.StartDate, request.EndDate, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(importedJobs.ToPagedResult(page, pageSize)));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<PagedResult<ScheduledJobDto>>.NotFound($"Template {templateId} not found."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing jobs from template {TemplateId}", templateId);
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while importing jobs from template."));
        }
    }

    [HttpGet("export")]
    public async Task<ActionResult<ApiResponse<string>>> ExportSchedule([FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var exportData = await _bulkManager.ExportScheduleAsync(fromDate, toDate, cancellationToken);
            return Ok(ApiResponse<string>.Ok(exportData));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting schedule");
            return StatusCode(500, ApiResponse<string>.InternalError("An error occurred while exporting schedule."));
        }
    }

    [HttpPost("cleanup/completed")]
    public async Task<ActionResult<ApiResponse<object>>> CleanupCompletedJobs([FromBody] CleanupJobsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _maintenanceManager.CleanupCompletedJobsAsync(request.BeforeDate, cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up completed jobs");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while cleaning up completed jobs."));
        }
    }
}
