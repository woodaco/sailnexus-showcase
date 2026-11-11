using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Schedule conflict detection, resolution, and recurrence updates.
/// Recurrence lives here (not in <see cref="ScheduleJobsController"/>)
/// because changing recurrence is the most common trigger for new
/// conflicts — keeping them in one controller makes that workflow a
/// single dependency cluster.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleConflictsController : ControllerBase
{
    private readonly IScheduleConflictManager _conflictManager;
    private readonly IScheduleRecurrenceManager _recurrenceManager;
    private readonly ILogger<ScheduleConflictsController> _logger;

    public ScheduleConflictsController(
        IScheduleConflictManager conflictManager,
        IScheduleRecurrenceManager recurrenceManager,
        ILogger<ScheduleConflictsController> logger)
    {
        _conflictManager = conflictManager;
        _recurrenceManager = recurrenceManager;
        _logger = logger;
    }

    [HttpGet("conflicts")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduleConflictDto>>>> GetConflicts(
        [FromQuery] bool includeResolved = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var conflicts = await _conflictManager.GetConflictsAsync(includeResolved, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduleConflictDto>>.Ok(conflicts.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting conflicts");
            return StatusCode(500, ApiResponse<PagedResult<ScheduleConflictDto>>.InternalError("An error occurred while retrieving conflicts."));
        }
    }

    [HttpGet("jobs/{id:int}/conflicts")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduleConflictDto>>>> GetConflictsForJob(int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var conflicts = await _conflictManager.GetConflictsForJobAsync(id, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduleConflictDto>>.Ok(conflicts.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting conflicts for job {JobId}", id);
            return StatusCode(500, ApiResponse<PagedResult<ScheduleConflictDto>>.InternalError("An error occurred while retrieving job conflicts."));
        }
    }

    [HttpPost("jobs/{id:int}/detect-conflicts")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduleConflictDto>>>> DetectConflicts(int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var conflicts = await _conflictManager.DetectConflictsAsync(id, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduleConflictDto>>.Ok(conflicts.ToPagedResult(page, pageSize)));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<PagedResult<ScheduleConflictDto>>.NotFound($"Scheduled job {id} not found."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting conflicts for job {JobId}", id);
            return StatusCode(500, ApiResponse<PagedResult<ScheduleConflictDto>>.InternalError("An error occurred while detecting conflicts."));
        }
    }

    [HttpGet("jobs/{id:int}/has-conflicts")]
    public async Task<ActionResult<ApiResponse<bool>>> HasConflicts(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var hasConflicts = await _conflictManager.HasConflictsAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(hasConflicts));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking conflicts for job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while checking for conflicts."));
        }
    }

    [HttpPost("conflicts/{conflictId}/resolve")]
    public async Task<ActionResult<ApiResponse<object>>> ResolveConflict(int conflictId, [FromBody] ResolveConflictRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _conflictManager.ResolveConflictAsync(conflictId, request.ResolutionMethod, request.Notes, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.NotFound($"Conflict {conflictId} not found."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resolving conflict {ConflictId}", conflictId);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while resolving the conflict."));
        }
    }

    [HttpPost("jobs/{id:int}/auto-resolve-conflicts")]
    public async Task<ActionResult<ApiResponse<bool>>> AutoResolveConflicts(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resolved = await _conflictManager.AutoResolveConflictsAsync(id, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(resolved));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error auto-resolving conflicts for job {JobId}", id);
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while auto-resolving conflicts."));
        }
    }

    [HttpGet("jobs/{id:int}/next-scheduled-time")]
    public async Task<ActionResult<ApiResponse<DateTime?>>> GetNextScheduledTime(int id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var nextTime = await _recurrenceManager.GetNextScheduledTimeAsync(id, cancellationToken);
            return Ok(ApiResponse<DateTime?>.Ok(nextTime));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting next scheduled time for job {JobId}", id);
            return StatusCode(500, ApiResponse<DateTime?>.InternalError("An error occurred while calculating next scheduled time."));
        }
    }

    [HttpPut("jobs/{id:int}/recurrence")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateRecurrence(int id, [FromBody] UpdateRecurrenceRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _recurrenceManager.UpdateRecurrenceAsync(id, request.RecurrenceType, request.CronExpression, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating recurrence for job {JobId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while updating recurrence."));
        }
    }
}
