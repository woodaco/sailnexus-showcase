using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Cron-expression utilities: validate, preview future occurrences,
/// look up jobs scheduled for a specific date. Kept separate from the
/// rest of the schedule surface because these are pure expression
/// helpers — they touch no job lifecycle state, share no helpers with
/// the rest of the controller family, and are reached by the cron
/// builder in the admin UI (which is a self-contained dialog). Merging
/// them into <see cref="ScheduleJobsController"/> would re-fatten that
/// already-large surface without sharing any code.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleCronController : ControllerBase
{
    private readonly IScheduleRecurrenceManager _recurrenceManager;
    private readonly ILogger<ScheduleCronController> _logger;

    public ScheduleCronController(
        IScheduleRecurrenceManager recurrenceManager,
        ILogger<ScheduleCronController> logger)
    {
        _recurrenceManager = recurrenceManager;
        _logger = logger;
    }

    [HttpGet("jobs/scheduled-for/{date}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetJobsScheduledForDate(
        DateTime date,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var jobs = await _recurrenceManager.GetJobsScheduledForDateAsync(date, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(jobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting jobs scheduled for {Date}", date);
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving scheduled jobs."));
        }
    }

    [HttpPost("validate-cron")]
    public async Task<ActionResult<ApiResponse<bool>>> ValidateCronExpression([FromBody] ValidateCronRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var isValid = await _recurrenceManager.ValidateCronExpressionAsync(request.CronExpression, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(isValid));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating cron expression");
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while validating cron expression."));
        }
    }

    [HttpPost("preview-cron")]
    public async Task<ActionResult<ApiResponse<List<DateTime>>>> PreviewCronSchedule([FromBody] PreviewCronRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var occurrences = await _recurrenceManager.GetNextOccurrencesAsync(
                request.CronExpression,
                request.Count,
                request.StartFrom, cancellationToken);
            return Ok(ApiResponse<List<DateTime>>.Ok(occurrences.ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error previewing cron schedule");
            return StatusCode(500, ApiResponse<List<DateTime>>.InternalError("An error occurred while previewing cron schedule."));
        }
    }
}
