#nullable enable
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Services;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// W4-4 — Admin-facing surface for the boat-enrichment dead-letter queue.
///
/// <para>
/// Dead-lettered jobs are <see cref="SailNexus.Models.Enrichment.BoatEnrichmentJob"/>
/// rows that exhausted their retry budget AND were classified retryable —
/// the pipeline (<c>BoatEnrichmentPipeline.HandleFailure</c>) sets
/// <c>Status = DeadLettered</c> in that case and emits a metric. Non-retryable
/// failures land in <c>Status = Failed</c> and are surfaced by the regular
/// enrichment list endpoint.
/// </para>
///
/// <para>
/// Two endpoints, both admin-gated:
/// <list type="bullet">
///   <item><c>GET /api/admin/enrichment/dlq</c> — paged list, slim DTO.</item>
///   <item><c>POST /api/admin/enrichment/dlq/{id}/replay</c> — re-queue.</item>
/// </list>
/// Both ride the canonical <see cref="ApiResponse{T}"/> / <see cref="PagedResult{T}"/>
/// envelope so the SPA can consume via <c>apiService.getPaged</c>.
/// </para>
/// </summary>
[ApiController]
[Route("api/admin/enrichment")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class AdminEnrichmentDlqController : ControllerBase
{
    private readonly IBoatEnrichmentManager _manager;
    private readonly IUserService _userService;
    private readonly ILogger<AdminEnrichmentDlqController> _logger;

    public AdminEnrichmentDlqController(
        IBoatEnrichmentManager manager,
        IUserService userService,
        ILogger<AdminEnrichmentDlqController> logger)
    {
        _manager = manager;
        _userService = userService;
        _logger = logger;
    }

    /// <summary>
    /// Paged listing of enrichment jobs in the DeadLettered state, newest
    /// first (by <c>CompletedUtc</c> fallback to <c>CreatedUtc</c>). Returns
    /// the slim <see cref="DlqJobDto"/> — full job + matches are fetched
    /// via the existing <c>GET /api/boatenrichment/jobs/{id}</c> when the
    /// operator drills in.
    /// </summary>
    [HttpGet("dlq")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<DlqJobDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<DlqJobDto>>>> ListDlq(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _manager.ListDeadLetteredAsync(page, pageSize, ct);
        return Ok(ApiResponse<PagedResult<DlqJobDto>>.Ok(result, "Dead-lettered enrichment jobs retrieved"));
    }

    /// <summary>
    /// Replay a single dead-lettered job — flips Status back to Queued,
    /// resets AttemptCount + CorrelationId, and enqueues a fresh Hangfire
    /// run. Rejects jobs that are not currently dead-lettered (use the
    /// existing <c>POST /api/boatenrichment/jobs/{id}/retry</c> for plain
    /// Failed / Cancelled).
    /// </summary>
    [HttpPost("dlq/{id:int}/replay")]
    [ProducesResponseType(typeof(ApiResponse<DlqReplayResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<DlqReplayResultDto>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<DlqReplayResultDto>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<DlqReplayResultDto>>> Replay(int id, CancellationToken ct)
    {
        try
        {
            var result = await _manager.ReplayDeadLetteredAsync(id, await GetUserIdAsync(ct), ct);
            return Ok(ApiResponse<DlqReplayResultDto>.Ok(result, result.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DlqReplayResultDto>.NotFound(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "DLQ replay rejected for job {JobId}", id);
            return Conflict(ApiResponse<DlqReplayResultDto>.Conflict(ex.Message));
        }
    }

    /// <summary>
    /// AspNetUserId is a Guid string, not an int — `int.TryParse` silently
    /// returned 0 for every authenticated request, so DLQ replays were
    /// recorded against "user 0" and bypassed the per-user audit trail.
    /// Resolve via <see cref="IUserService"/> instead (mirrors
    /// <c>BoatEnrichmentController.GetUserIdAsync</c>) so the manager sees the
    /// real internal user id.
    /// </summary>
    private Task<int> GetUserIdAsync(CancellationToken ct = default)
    {
        var aspNetUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? string.Empty;
        return _userService.GetUserIdAsync(aspNetUserId, ct);
    }
}
