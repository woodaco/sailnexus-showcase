#nullable enable
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Services;
using SailNexus.Services.Enrichment;

namespace SailNexus.Controllers.Boats;

[ApiController]
[Route("api/boatenrichment")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class BoatEnrichmentController : ControllerBase
{
    private readonly IBoatEnrichmentManager _manager;
    private readonly IUserService _userService;
    private readonly ILogger<BoatEnrichmentController> _logger;

    public BoatEnrichmentController(
        IBoatEnrichmentManager manager,
        IUserService userService,
        ILogger<BoatEnrichmentController> logger)
    {
        _manager = manager;
        _userService = userService;
        _logger = logger;
    }

    [HttpPost("jobs")]
    [ProducesResponseType(typeof(ApiResponse<BoatEnrichmentJobDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<BoatEnrichmentJobDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<BoatEnrichmentJobDto>), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Start([FromBody] StartEnrichmentRunRequest request, CancellationToken ct)
    {
        try
        {
            var dto = await _manager.StartAsync(request, await GetUserIdAsync(ct), ct);
            return CreatedAtAction(nameof(Get), new { id = dto.Id }, ApiResponse<BoatEnrichmentJobDto>.Ok(dto, "Enrichment job started"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatEnrichmentJobDto>.ValidationError(ex.Message));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already active"))
        {
            return Conflict(ApiResponse<BoatEnrichmentJobDto>.Conflict(ex.Message));
        }
    }

    [HttpGet("jobs/{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<BoatEnrichmentJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<BoatEnrichmentJobDto>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Get(int id, CancellationToken ct)
    {
        var job = await _manager.GetAsync(id, ct);
        return job is null
            ? NotFound(ApiResponse<BoatEnrichmentJobDto>.NotFound($"Enrichment job {id} not found."))
            : Ok(ApiResponse<BoatEnrichmentJobDto>.Ok(job, "Enrichment job retrieved"));
    }

    [HttpGet("jobs")]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatEnrichmentJobDto>>>> List(
        [FromQuery] EnrichmentJobFilter filter,
        CancellationToken ct)
    {
        var result = await _manager.ListAsync(filter, ct);
        return Ok(ApiResponse<PagedResult<BoatEnrichmentJobDto>>.Ok(result, "Enrichment jobs retrieved successfully"));
    }

    [HttpPost("jobs/{id:int}/approve")]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Approve(
        int id, [FromBody] ApproveEnrichmentMatchRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await _manager.ApproveAsync(id, req.MatchId, await GetUserIdAsync(ct), req.Notes, ct);
            return Ok(ApiResponse<BoatEnrichmentJobDto>.Ok(dto, "Enrichment job approved"));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<BoatEnrichmentJobDto>.NotFound(ex.Message)); }
        catch (InvalidOperationException ex) { return Conflict(ApiResponse<BoatEnrichmentJobDto>.Conflict(ex.Message)); }
    }

    [HttpPost("jobs/{id:int}/reject")]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Reject(
        int id, [FromBody] RejectEnrichmentJobRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await _manager.RejectAsync(id, await GetUserIdAsync(ct), req.Reason, ct);
            return Ok(ApiResponse<BoatEnrichmentJobDto>.Ok(dto, "Enrichment job rejected"));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<BoatEnrichmentJobDto>.NotFound(ex.Message)); }
    }

    [HttpPost("jobs/bulk-approve")]
    [ProducesResponseType(typeof(ApiResponse<BulkEnrichmentResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BulkEnrichmentResultDto>>> BulkApprove(
        [FromBody] BulkApproveEnrichmentRequest request,
        CancellationToken ct)
    {
        if (request?.Items is null || request.Items.Count == 0)
        {
            return BadRequest(ApiResponse<BulkEnrichmentResultDto>.ValidationError("items is required"));
        }

        var userId = await GetUserIdAsync(ct);
        var successes = new List<int>();
        var failures = new List<BulkEnrichmentFailureDto>();

        foreach (var item in request.Items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await _manager.ApproveAsync(item.Id, item.MatchId, userId, request.Notes, ct);
                successes.Add(item.Id);
            }
            catch (KeyNotFoundException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(item.Id, "NotFound", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(item.Id, "Conflict", ex.Message));
            }
            catch (ArgumentException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(item.Id, "BadRequest", ex.Message));
            }
        }

        return Ok(ApiResponse<BulkEnrichmentResultDto>.Ok(
            new BulkEnrichmentResultDto(successes.Count, failures.Count, successes, failures),
            "Bulk approve completed"));
    }

    [HttpPost("jobs/bulk-reject")]
    [ProducesResponseType(typeof(ApiResponse<BulkEnrichmentResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BulkEnrichmentResultDto>>> BulkReject(
        [FromBody] BulkRejectEnrichmentRequest request,
        CancellationToken ct)
    {
        if (request?.Ids is null || request.Ids.Count == 0)
        {
            return BadRequest(ApiResponse<BulkEnrichmentResultDto>.ValidationError("ids is required"));
        }
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(ApiResponse<BulkEnrichmentResultDto>.ValidationError("reason is required"));
        }

        var userId = await GetUserIdAsync(ct);
        var successes = new List<int>();
        var failures = new List<BulkEnrichmentFailureDto>();

        foreach (var id in request.Ids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await _manager.RejectAsync(id, userId, request.Reason, ct);
                successes.Add(id);
            }
            catch (KeyNotFoundException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(id, "NotFound", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(id, "Conflict", ex.Message));
            }
            catch (ArgumentException ex)
            {
                failures.Add(new BulkEnrichmentFailureDto(id, "BadRequest", ex.Message));
            }
        }

        return Ok(ApiResponse<BulkEnrichmentResultDto>.Ok(
            new BulkEnrichmentResultDto(successes.Count, failures.Count, successes, failures),
            "Bulk reject completed"));
    }

    [HttpPost("jobs/{id:int}/cancel")]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Cancel(int id, CancellationToken ct)
    {
        try
        {
            var dto = await _manager.CancelAsync(id, await GetUserIdAsync(ct), ct);
            return Ok(ApiResponse<BoatEnrichmentJobDto>.Ok(dto, "Enrichment job cancelled"));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<BoatEnrichmentJobDto>.NotFound(ex.Message)); }
    }

    [HttpPost("jobs/{id:int}/retry")]
    public async Task<ActionResult<ApiResponse<BoatEnrichmentJobDto>>> Retry(int id, CancellationToken ct)
    {
        try
        {
            var dto = await _manager.RetryAsync(id, await GetUserIdAsync(ct), ct);
            return Ok(ApiResponse<BoatEnrichmentJobDto>.Ok(dto, "Enrichment job retried"));
        }
        catch (KeyNotFoundException ex) { return NotFound(ApiResponse<BoatEnrichmentJobDto>.NotFound(ex.Message)); }
        catch (InvalidOperationException ex) { return Conflict(ApiResponse<BoatEnrichmentJobDto>.Conflict(ex.Message)); }
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<EnrichmentStatsDto>>> Stats(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct)
    {
        var toUtc = to ?? DateTime.UtcNow;
        var fromUtc = from ?? toUtc.AddDays(-7);
        var stats = await _manager.GetStatsAsync(fromUtc, toUtc, ct);
        return Ok(ApiResponse<EnrichmentStatsDto>.Ok(stats, "Enrichment stats retrieved"));
    }

    /// <summary>
    /// Per-stage p50/p95/p99/max duration over the requested window (default
    /// 24h, capped at <see cref="EnrichmentStageDurationCollector.MaxRetention"/>).
    /// Backs the admin dashboard's stage-duration histogram drilldown.
    /// </summary>
    [HttpGet("stage-durations")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<StageDurationSummary>>), StatusCodes.Status200OK)]
    public ActionResult<ApiResponse<PagedResult<StageDurationSummary>>> StageDurations(
        [FromQuery] int windowHours,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromServices] EnrichmentStageDurationCollector collector)
    {
        var hours = windowHours <= 0 ? 24 : windowHours;
        var summaries = collector.Summarize(TimeSpan.FromHours(hours));
        var paged = summaries.ToPagedResult(page <= 0 ? 1 : page, pageSize <= 0 ? 100 : pageSize);
        return Ok(ApiResponse<PagedResult<StageDurationSummary>>.Ok(paged, "Stage durations retrieved"));
    }

    /// <summary>
    /// W6-13: AspNetUserId is a Guid string, not an int — `int.TryParse`
    /// silently returned 0 for every authenticated request, which scoped
    /// every enrichment action to "user 0" and effectively bypassed the
    /// per-user audit trail. Resolve via <see cref="IUserService"/> instead
    /// so the manager sees the real internal user id.
    /// </summary>
    private Task<int> GetUserIdAsync(CancellationToken ct = default)
    {
        var aspNetUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? string.Empty;
        return _userService.GetUserIdAsync(aspNetUserId, ct);
    }
}

public sealed record BulkApproveEnrichmentItem(int Id, int MatchId);

public sealed record BulkApproveEnrichmentRequest(
    System.Collections.Generic.IReadOnlyList<BulkApproveEnrichmentItem> Items,
    string? Notes);

public sealed record BulkRejectEnrichmentRequest(
    System.Collections.Generic.IReadOnlyList<int> Ids,
    string Reason);

public sealed record BulkEnrichmentFailureDto(int Id, string Code, string Message);

public sealed record BulkEnrichmentResultDto(
    int SuccessCount,
    int FailureCount,
    System.Collections.Generic.IReadOnlyList<int> Succeeded,
    System.Collections.Generic.IReadOnlyList<BulkEnrichmentFailureDto> Failures);
