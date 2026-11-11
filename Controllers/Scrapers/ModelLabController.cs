using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.ModelLab;
using SailNexus.Services.ModelLab;

namespace SailNexus.Controllers.Scrapers;

[ApiController]
[Route("api/model-lab")]
[Authorize]
public class ModelLabController : ControllerBase
{
    private readonly IModelLabRunService _runs;
    private readonly IModelLabBatchService _batches;
    private readonly IModelLabSourceService _sources;
    private readonly IModelLabCallbackService _callbacks;
    private readonly ILogger<ModelLabController> _logger;

    public ModelLabController(
        IModelLabRunService runs,
        IModelLabBatchService batches,
        IModelLabSourceService sources,
        IModelLabCallbackService callbacks,
        ILogger<ModelLabController> logger)
    {
        _runs = runs;
        _batches = batches;
        _sources = sources;
        _callbacks = callbacks;
        _logger = logger;
    }

    // ── Run lifecycle ────────────────────────────────────────────

    [HttpPost("runs")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ModelLabRunStartResponseDto>>> StartRun(
        [FromBody] ModelLabRunRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var response = await _runs.StartRunAsync(request, userId, ct);
            return Accepted(ApiResponse<ModelLabRunStartResponseDto>.Ok(response));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments starting Model Lab run");
            return ScraperErrorResults.SanitizedEnvelope(HttpContext, StatusCodes.Status400BadRequest, "Invalid Model Lab run request");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation starting Model Lab run");
            return ScraperErrorResults.SanitizedEnvelope(HttpContext, StatusCodes.Status422UnprocessableEntity, "Cannot start Model Lab run in current state");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start Model Lab run");
            return ScraperErrorResults.ServerErrorEnvelope(HttpContext, "Failed to start Model Lab run");
        }
    }

    [HttpGet("runs/{id:int}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ModelLabRunDto>>> GetRun(int id, CancellationToken ct)
    {
        var run = await _runs.GetRunAsync(id, ct);
        if (run == null) return NotFound(ApiResponse<ModelLabRunDto>.NotFound($"Model Lab run {id} not found."));
        return Ok(ApiResponse<ModelLabRunDto>.Ok(run));
    }

    [HttpPost("runs/{id:int}/cancel")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> CancelRun(int id, CancellationToken ct)
    {
        var ok = await _runs.CancelRunAsync(id, ct);
        if (!ok) return Conflict(ApiResponse<object>.Conflict("Run is not running"));
        return NoContent();
    }

    [HttpGet("runs")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<ModelLabRunListDto>>>> ListRuns(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sourceType = null,
        [FromQuery] string? templateKey = null,
        [FromQuery] string? modelId = null,
        [FromQuery] DateTime? createdAfter = null,
        CancellationToken ct = default)
    {
        var result = await _runs.ListRunsAsync(
            page, pageSize, sourceType, templateKey, modelId, createdAfter, ct);
        return Ok(ApiResponse<PagedResult<ModelLabRunListDto>>.Ok(result));
    }

    [HttpGet("leaderboard")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<ModelLabLeaderboardRowDto>>>> GetLeaderboard(
        [FromQuery] string? templateKey = null,
        [FromQuery] int minRuns = 1,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var rows = await _runs.GetLeaderboardAsync(templateKey, minRuns, ct);
        return Ok(ApiResponse<PagedResult<ModelLabLeaderboardRowDto>>.Ok(rows.ToPagedResult(page, pageSize)));
    }

    // ── Source enumeration ───────────────────────────────────────

    [HttpGet("sources/captures")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<ModelLabSourceCaptureDto>>>> ListCaptures(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? domain = null,
        CancellationToken ct = default)
    {
        var result = await _sources.ListCaptureSourcesAsync(page, pageSize, domain, ct);
        return Ok(ApiResponse<PagedResult<ModelLabSourceCaptureDto>>.Ok(result));
    }

    [HttpGet("sources/captures/{captureId:int}/html")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<IActionResult> GetCaptureHtml(int captureId, CancellationToken ct)
    {
        var result = await _sources.GetCaptureHtmlAsync(captureId, ct);
        if (result == null) return NotFound();
        return Ok(new
        {
            html = result.Value.Html,
            url = result.Value.Url,
            pageTitle = result.Value.PageTitle,
        });
    }

    [HttpGet("sources/fixtures")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<ModelLabSourceFixtureDto>>>> ListFixtures(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var result = await _sources.ListFixtureSourcesAsync(search, ct);
        return Ok(ApiResponse<PagedResult<ModelLabSourceFixtureDto>>.Ok(result.ToPagedResult(page, pageSize)));
    }

    // ── Model options ────────────────────────────────────────────

    [HttpGet("models")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<ModelLabModelOptionDto>>>> ListModels(
        [FromQuery] string capability = "text",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var options = await _sources.ListModelOptionsAsync(capability, ct);
        return Ok(ApiResponse<PagedResult<ModelLabModelOptionDto>>.Ok(options.ToPagedResult(page, pageSize)));
    }

    // ── Batch (Phase 6) ──────────────────────────────────────────

    [HttpPost("runs/batch")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ModelLabBatchStartResponseDto>>> StartBatch(
        [FromBody] ModelLabBatchRequestDto request,
        CancellationToken ct)
    {
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var response = await _batches.StartBatchAsync(request, userId, ct);
            return Accepted(ApiResponse<ModelLabBatchStartResponseDto>.Ok(response));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments starting Model Lab batch");
            return ScraperErrorResults.SanitizedEnvelope(HttpContext, StatusCodes.Status400BadRequest, "Invalid Model Lab batch request");
        }
    }

    [HttpGet("batches/{batchId:int}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ModelLabBatchDto>>> GetBatch(int batchId, CancellationToken ct)
    {
        var batch = await _batches.GetBatchAsync(batchId, ct);
        if (batch == null) return NotFound(ApiResponse<ModelLabBatchDto>.NotFound($"Model Lab batch {batchId} not found."));
        return Ok(ApiResponse<ModelLabBatchDto>.Ok(batch));
    }

    // ── Python → .NET callback ───────────────────────────────────

    [HttpPost("runs/callback")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<IActionResult> ReportCallback(
        [FromBody] ModelLabReportCallbackDto report,
        CancellationToken ct)
    {
        try
        {
            await _callbacks.ApplyReportCallbackAsync(report, ct);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid Model Lab callback payload for run_guid={RunGuid}", report?.RunId);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status400BadRequest, "Invalid Model Lab callback payload");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ModelLab callback apply failed for run_guid={RunGuid}", report?.RunId);
            return ScraperErrorResults.ServerError(HttpContext, "Model Lab callback failed");
        }
    }
}
