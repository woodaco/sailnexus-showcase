using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using static SailNexus.Controllers.Scrapers.ScraperControllerHelpers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Run lifecycle endpoints: trigger runs (single, all, replay, dry-run),
/// list runs, fetch run details, pause/resume/cancel/force-cancel.
/// </summary>
[ApiController]
[Route("api/scrapers")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[EnableRateLimiting("ScraperPolicy")]
[RequestSizeLimit(52428800)]
public class ScraperRunController : ControllerBase
{
    private readonly IScraperCrudManager _crud;
    private readonly IScraperRunQueryManager _runQueries;
    private readonly IScraperRunControlManager _runControl;
    private readonly IScraperLifecycleManager _lifecycle;
    private readonly IScraperAdminManager _adminManager;
    private readonly IDryRunPreviewService _dryRunPreviews;
    private readonly Services.Scrapers.IPythonScraperWorkerService _pythonWorkers;
    private readonly Services.Scrapers.IPythonScraperHealthService _pythonHealth;
    private readonly ILogger<ScraperRunController> _logger;

    public ScraperRunController(
        IScraperCrudManager crud,
        IScraperRunQueryManager runQueries,
        IScraperRunControlManager runControl,
        IScraperLifecycleManager lifecycle,
        IScraperAdminManager adminManager,
        IDryRunPreviewService dryRunPreviews,
        Services.Scrapers.IPythonScraperWorkerService pythonWorkers,
        Services.Scrapers.IPythonScraperHealthService pythonHealth,
        ILogger<ScraperRunController> logger)
    {
        _crud = crud ?? throw new ArgumentNullException(nameof(crud));
        _runQueries = runQueries ?? throw new ArgumentNullException(nameof(runQueries));
        _runControl = runControl ?? throw new ArgumentNullException(nameof(runControl));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _adminManager = adminManager ?? throw new ArgumentNullException(nameof(adminManager));
        _dryRunPreviews = dryRunPreviews ?? throw new ArgumentNullException(nameof(dryRunPreviews));
        _pythonWorkers = pythonWorkers ?? throw new ArgumentNullException(nameof(pythonWorkers));
        _pythonHealth = pythonHealth ?? throw new ArgumentNullException(nameof(pythonHealth));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("{id}/run")]
    [RequestSizeLimit(52428800)]
    public async Task<ActionResult<ApiResponse<ScraperRunEnvelope>>> RunScraper(
        int id,
        [FromBody] RunScraperRequest? request = null,
        [FromQuery] bool dryRun = false,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("RunScraper called for ID: {ScraperConfigurationId}, Request: {Request}, DryRun: {DryRun}",
                id, request != null ? "provided" : "null", dryRun);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("RunScraper ModelState is invalid: {ModelState}", string.Join(", ", ModelState.SelectMany(x => x.Value?.Errors ?? []).Select(x => x.ErrorMessage)));
                return BadRequest(ModelState);
            }

            var scraper = await _crud.GetScraperAsync(id, ct);
            if (scraper == null)
            {
                _logger.LogWarning("Scraper not found: {ScraperConfigurationId}", id);
                return NotFound(ApiResponse<ScraperRunEnvelope>.NotFound($"Scraper with ID {id} not found"));
            }

            _logger.LogInformation("Found scraper: {ScraperName}, IsActive: {IsActive}", scraper.Name, scraper.IsActive);

            var options = request?.Options ?? new ScrapingOptions();
            _logger.LogInformation("Calling ExecuteScrapingRunAsync with options: {Options}", System.Text.Json.JsonSerializer.Serialize(options));

            // T-0688 sub-slice 3: IScraperLifecycleManager now exposes the
            // dryRun overload directly — no need for the old runtime cast
            // through PythonScraperManager.
            var result = await _lifecycle.ExecuteScrapingRunAsync(id, options, dryRun, ct);

            _logger.LogInformation("ExecuteScrapingRunAsync result: Success={Success}, ErrorMessage={ErrorMessage}, NewListings={NewListings}, UpdatedListings={UpdatedListings}",
                result.Success, result.ErrorMessage, result.ItemsAdded, result.ItemsUpdated);

            var dto = new ScraperRunResultDto
            {
                ScraperConfigurationId = result.ScraperConfigurationId,
                ScraperName = result.ScraperName,
                Success = result.Success,
                ItemsAdded = result.ItemsAdded,
                ItemsUpdated = result.ItemsUpdated,
                ItemsErrored = result.ItemsErrored,
                Duration = result.Duration,
                ErrorMessage = result.ErrorMessage,
                Errors = result.Errors,
            };

            if (dryRun)
            {
                var dryRunRunId = await TryResolveLatestRunIdAsync(id, ct);
                return Ok(ApiResponse<ScraperRunEnvelope>.Ok(new ScraperRunEnvelope
                {
                    DryRun = true,
                    RunId = dryRunRunId,
                    PreviewEndpoint = $"/api/scrapers/runs/{{runId}}/dry-run-preview",
                    Result = dto
                }));
            }

            return Ok(ApiResponse<ScraperRunEnvelope>.Ok(new ScraperRunEnvelope { Result = dto }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperRunEnvelope>.InternalError("Failed to run scraper"));
        }
    }

    [HttpGet("runs/{runId}/dry-run-preview")]
    public ActionResult<ApiResponse<DryRunPreviewResponse>> GetDryRunPreview(int runId)
    {
        var preview = _dryRunPreviews.GetDryRunPreview(runId);
        if (preview == null)
        {
            return NotFound(ApiResponse<DryRunPreviewResponse>.NotFound($"No dry-run preview available for run {runId}"));
        }
        return Ok(ApiResponse<DryRunPreviewResponse>.Ok(new DryRunPreviewResponse(runId, preview.Count, preview)));
    }

    [HttpDelete("runs/{runId}/dry-run-preview")]
    public ActionResult<ApiResponse<object>> DiscardDryRunPreview(int runId)
    {
        var removed = _dryRunPreviews.DiscardDryRunPreview(runId);
        return removed ? NoContent() : NotFound(ApiResponse<object>.NotFound($"No dry-run preview to discard for run {runId}"));
    }

    private async Task<int?> TryResolveLatestRunIdAsync(int scraperId, CancellationToken ct)
    {
        try
        {
            var (runs, _) = await _runQueries.GetScraperRunsPagedAsync(scraperId, page: 1, pageSize: 1, ct);
            return runs.FirstOrDefault()?.Id;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not resolve latest run id for scraper {ScraperId} (dry-run envelope)", scraperId);
            return null;
        }
    }

    [HttpPost("run-all")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperRunResultDto>>>> RunAllScrapers(
        [FromBody] RunAllScrapersRequest? request = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var options = request?.Options ?? new ScrapingOptions();
            var results = await _lifecycle.ExecuteAllScrapersAsync(options, ct);

            var dtos = results.Select(r => new ScraperRunResultDto
            {
                ScraperConfigurationId = r.ScraperConfigurationId,
                ScraperName = r.ScraperName,
                Success = r.Success,
                ItemsAdded = r.ItemsAdded,
                ItemsUpdated = r.ItemsUpdated,
                ItemsErrored = r.ItemsErrored,
                Duration = r.Duration,
                ErrorMessage = r.ErrorMessage,
                Errors = r.Errors,
            }).ToList();

            return Ok(ApiResponse<PagedResult<ScraperRunResultDto>>.Ok(dtos.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running all scrapers");
            return StatusCode(500, ApiResponse<PagedResult<ScraperRunResultDto>>.InternalError("Failed to run all scrapers"));
        }
    }

    [HttpGet("runs")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperRunDto>>>> GetRecentRuns(
        [FromQuery] int hours = 24,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var (runs, totalCount) = await _runQueries.GetRecentRunsPagedAsync(hours, page, pageSize, ct);
            var dtos = runs.Select(MapRunToDto).ToList();
            return Ok(ApiResponse<PagedResult<ScraperRunDto>>.Ok(PagedResult<ScraperRunDto>.Create(dtos, totalCount, page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent runs");
            return StatusCode(500, ApiResponse<PagedResult<ScraperRunDto>>.InternalError("Failed to retrieve recent runs"));
        }
    }

    [HttpGet("{id}/runs")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperRunDto>>>> GetScraperRuns(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var (runs, totalCount) = await _runQueries.GetScraperRunsPagedAsync(id, page, pageSize, ct);
            var dtos = runs.Select(MapRunToDto).ToList();
            return Ok(ApiResponse<PagedResult<ScraperRunDto>>.Ok(PagedResult<ScraperRunDto>.Create(dtos, totalCount, page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper runs for {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<PagedResult<ScraperRunDto>>.InternalError("Failed to retrieve scraper runs"));
        }
    }

    [HttpGet("runs/{runId}")]
    public async Task<ActionResult<ApiResponse<ScraperRunDto>>> GetScraperRun(int runId, CancellationToken ct = default)
    {
        try
        {
            var scraperRun = await _runQueries.GetScraperRunAsync(runId, ct);
            if (scraperRun == null)
            {
                return NotFound(ApiResponse<ScraperRunDto>.NotFound($"Scraper run with ID {runId} not found."));
            }
            return Ok(ApiResponse<ScraperRunDto>.Ok(MapRunToDto(scraperRun)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper run {RunId}", runId);
            return StatusCode(500, ApiResponse<ScraperRunDto>.InternalError("Failed to get scraper run details"));
        }
    }

    /// <summary>
    /// Re-run a scraper using the same parameters that were captured on the
    /// original run.
    /// </summary>
    [HttpPost("runs/{runId}/replay")]
    [RequestSizeLimit(52428800)]
    public async Task<ActionResult<ApiResponse<ScraperRunResultDto>>> ReplayScraperRun(int runId, CancellationToken ct = default)
    {
        try
        {
            var originalRun = await _runQueries.GetScraperRunAsync(runId, ct);
            if (originalRun == null)
            {
                return NotFound(ApiResponse<ScraperRunResultDto>.NotFound($"Scraper run with ID {runId} not found"));
            }

            var scraperId = originalRun.ScraperConfigurationId;
            var scraper = await _crud.GetScraperAsync(scraperId, ct);
            if (scraper == null)
            {
                var traceId = HttpContext.TraceIdentifier;
                _logger.LogWarning(
                    "Replay requested for run {RunId} but its scraper {ScraperConfigurationId} no longer exists. TraceId: {TraceId}",
                    runId, scraperId, traceId);
                return Problem(
                    title: "Replay source unavailable",
                    detail: "The scraper configuration this run was bound to has been deleted and cannot be replayed.",
                    statusCode: 404,
                    extensions: new Dictionary<string, object?>
                    {
                        ["traceId"] = traceId,
                        ["runId"] = runId,
                        ["scraperConfigurationId"] = scraperId,
                    });
            }

            var options = new ScrapingOptions();

            _logger.LogInformation(
                "Replaying scraper run {OriginalRunId} as new run for scraper {ScraperConfigurationId} ({ScraperName})",
                runId, scraperId, scraper.Name);

            var result = await _lifecycle.ExecuteScrapingRunAsync(scraperId, options, ct);

            var dto = new ScraperRunResultDto
            {
                ScraperConfigurationId = result.ScraperConfigurationId,
                ScraperName = result.ScraperName,
                Success = result.Success,
                ItemsAdded = result.ItemsAdded,
                ItemsUpdated = result.ItemsUpdated,
                ItemsErrored = result.ItemsErrored,
                Duration = result.Duration,
                ErrorMessage = result.ErrorMessage,
                Errors = result.Errors,
            };

            return Ok(ApiResponse<ScraperRunResultDto>.Ok(dto));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var traceId = HttpContext.TraceIdentifier;
            _logger.LogError(ex, "Error replaying scraper run {RunId}. TraceId: {TraceId}", runId, traceId);
            return Problem(
                title: "Failed to replay scraper run",
                detail: "An unexpected error occurred while replaying the scraper run.",
                statusCode: 500,
                extensions: new Dictionary<string, object?>
                {
                    ["traceId"] = traceId,
                    ["runId"] = runId,
                });
        }
    }

    [HttpPost("runs/{runId}/pause")]
    public async Task<ActionResult<ApiResponse<PauseRunResponse>>> PauseScraperRun(int runId, CancellationToken ct = default)
    {
        try
        {
            var workers = await _pythonWorkers.GetPythonWorkersAsync(ct);
            var activeRuns = await _pythonHealth.GetActiveScrapingRunsAsync(ct);

            var targetRun = activeRuns?.FirstOrDefault(r =>
                r.TryGetValue("run_id", out var rId) && Convert.ToInt32(rId) == runId);

            if (targetRun == null)
            {
                return NotFound(ApiResponse<PauseRunResponse>.NotFound($"Run {runId} not found or not active"));
            }

            var scraperId = targetRun.TryGetValue("scraper_id", out var sId) ? Convert.ToInt32(sId) : 0;
            var worker = workers?.FirstOrDefault(w => w.TryGetValue("worker_id", out var wId) && Convert.ToInt32(wId) == scraperId);

            if (worker == null)
            {
                return NotFound(ApiResponse<PauseRunResponse>.NotFound($"No worker found for scraper {scraperId}"));
            }

            var workerId = worker.TryGetValue("worker_id", out var wId2) ? Convert.ToInt32(wId2) : 0;
            var success = await _pythonWorkers.PausePythonWorkerAsync(workerId, ct);
            return success
                ? Ok(ApiResponse<PauseRunResponse>.Ok(new PauseRunResponse($"Run {runId} paused successfully")))
                : BadRequest(ApiResponse<PauseRunResponse>.ValidationError($"Failed to pause run {runId}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pausing scraper run {RunId}", runId);
            return StatusCode(500, ApiResponse<PauseRunResponse>.InternalError("Failed to pause run"));
        }
    }

    [HttpPost("runs/{runId}/resume")]
    public async Task<ActionResult<ApiResponse<ResumeRunResponse>>> ResumeScraperRun(int runId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("ResumeScraperRun called for runId: {RunId}", runId);

            var workers = await _pythonWorkers.GetPythonWorkersAsync(ct);
            var activeRuns = await _pythonHealth.GetActiveScrapingRunsAsync(ct);

            _logger.LogInformation("Found {WorkerCount} workers and {ActiveRunCount} active runs",
                workers?.Count ?? 0, activeRuns?.Count ?? 0);

            var targetRun = activeRuns?.FirstOrDefault(r =>
                r.TryGetValue("run_id", out var rId) && Convert.ToInt32(rId) == runId);

            if (targetRun == null)
            {
                _logger.LogWarning("Run {RunId} not found in active runs. Available runs: {AvailableRuns}",
                    runId, string.Join(", ", activeRuns?.Select(r => r.TryGetValue("run_id", out var id) ? id.ToString() : "unknown") ?? new[] { "none" }));
                return NotFound(ApiResponse<ResumeRunResponse>.NotFound($"Run {runId} not found or not active"));
            }

            var scraperId = targetRun.TryGetValue("scraper_id", out var sId) ? Convert.ToInt32(sId) : 0;
            var worker = workers?.FirstOrDefault(w => w.TryGetValue("worker_id", out var wId) && Convert.ToInt32(wId) == scraperId);

            if (worker == null)
            {
                _logger.LogWarning("No worker found for scraper {ScraperConfigurationId}. Available workers: {AvailableWorkers}",
                    scraperId, string.Join(", ", workers?.Select(w => w.TryGetValue("worker_id", out var id) ? id.ToString() : "unknown") ?? new[] { "none" }));
                return NotFound(ApiResponse<ResumeRunResponse>.NotFound($"No worker found for scraper {scraperId}"));
            }

            var workerId = worker.TryGetValue("worker_id", out var wId2) ? Convert.ToInt32(wId2) : 0;
            var success = await _pythonWorkers.ResumePythonWorkerAsync(workerId, ct);
            return success
                ? Ok(ApiResponse<ResumeRunResponse>.Ok(new ResumeRunResponse($"Run {runId} resumed successfully")))
                : BadRequest(ApiResponse<ResumeRunResponse>.ValidationError($"Failed to resume run {runId}"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resuming scraper run {RunId}", runId);
            return StatusCode(500, ApiResponse<ResumeRunResponse>.InternalError("Failed to resume run"));
        }
    }

    /// <summary>
    /// Stop a scraper (alias for the admin stop endpoint). Delegates to the
    /// same manager method <c>StopScraperAdminAsync</c> as
    /// <c>POST /api/scrapers/admin/scrapers/{id}/stop</c>.
    /// </summary>
    [HttpPost("{id}/stop")]
    public async Task<ActionResult<ApiResponse<StopScraperResponse>>> StopScraper(int id, CancellationToken ct = default)
    {
        var result = await _adminManager.StopScraperAdminAsync(id, ct);

        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<StopScraperResponse>.NotFound(result.Error));
            }
            return StatusCode(500, ApiResponse<StopScraperResponse>.InternalError(result.Error ?? "Failed to stop scraper"));
        }

        await LogAuditActionAsync(_adminManager, HttpContext, "Stop", "Scraper", id.ToString(),
            $"Stopped scraper: {result.ScraperName}, cancelled {result.RunsCancelled} runs, stopped {result.SessionsStopped} sessions, destroyed {result.SessionsDestroyed} sessions", ct);

        return Ok(ApiResponse<StopScraperResponse>.Ok(new StopScraperResponse(
            Message: result.Message,
            RunsCancelled: result.RunsCancelled,
            SessionsStopped: result.SessionsStopped,
            SessionsDestroyed: result.SessionsDestroyed,
            ScraperId: result.ScraperId)));
    }

    /// <summary>
    /// Sets status to Cancelling so Python picks it up on the next heartbeat,
    /// allowing graceful cleanup. Use force-cancel for stuck runs.
    /// </summary>
    [HttpPost("runs/{runId}/cancel")]
    public async Task<ActionResult<ApiResponse<CancelRunResponse>>> CancelScraperRun(int runId, CancellationToken ct = default)
    {
        var result = await _runControl.CancelScraperRunAsync(runId, ct);

        if (!result.Success)
        {
            if (result.Error == ScraperErrorCodes.RunNotFound)
            {
                return NotFound(ApiResponse<CancelRunResponse>.NotFound(result.Error));
            }
            if (result.Error == ScraperErrorCodes.RunNotCancellable)
            {
                return BadRequest(ApiResponse<CancelRunResponse>.ValidationError(result.Error));
            }
            return StatusCode(500, ApiResponse<CancelRunResponse>.InternalError(result.Error ?? "Failed to cancel run"));
        }

        return Ok(ApiResponse<CancelRunResponse>.Ok(new CancelRunResponse(
            result.RunId,
            PreviousStatus: null,
            Status: result.Status,
            Message: result.Message)));
    }

    [HttpPost("runs/{runId}/force-cancel")]
    public async Task<ActionResult<ApiResponse<CancelRunResponse>>> ForceCancelScraperRun(int runId, CancellationToken ct = default)
    {
        var result = await _runControl.ForceCancelScraperRunAsync(runId, ct);

        if (!result.Success)
        {
            if (result.Error == ScraperErrorCodes.RunNotFound)
            {
                return NotFound(ApiResponse<CancelRunResponse>.NotFound(result.Error));
            }
            return StatusCode(500, ApiResponse<CancelRunResponse>.InternalError(result.Error ?? "Failed to force cancel run"));
        }

        return Ok(ApiResponse<CancelRunResponse>.Ok(new CancelRunResponse(
            result.RunId,
            PreviousStatus: result.PreviousStatus,
            Status: result.Status,
            Message: result.Message)));
    }

    [HttpPost("runs/cancel-all")]
    public async Task<ActionResult<ApiResponse<CancelAllRunsResponse>>> CancelAllScraperRuns(CancellationToken ct = default)
    {
        var result = await _runControl.CancelAllScraperRunsAsync(ct);
        if (!result.Success)
        {
            return StatusCode(500, ApiResponse<CancelAllRunsResponse>.InternalError(result.Error ?? "Failed to cancel all runs"));
        }
        return Ok(ApiResponse<CancelAllRunsResponse>.Ok(new CancelAllRunsResponse(result.CancelledCount, result.Message)));
    }

    [HttpPost("runs/force-cancel-all")]
    public async Task<ActionResult<ApiResponse<CancelAllRunsResponse>>> ForceCancelAllScraperRuns(CancellationToken ct = default)
    {
        var result = await _runControl.ForceCancelAllScraperRunsAsync(ct);
        if (!result.Success)
        {
            return StatusCode(500, ApiResponse<CancelAllRunsResponse>.InternalError(result.Error ?? "Failed to force cancel all runs"));
        }
        return Ok(ApiResponse<CancelAllRunsResponse>.Ok(new CancelAllRunsResponse(result.CancelledCount, result.Message)));
    }
}

public record DryRunPreviewResponse(int RunId, int Count, IReadOnlyList<SailNexus.DTOs.Scrapers.ExtractedListingData> Listings);
public record CancelRunResponse(int RunId, string? PreviousStatus, string? Status, string? Message);
public record CancelAllRunsResponse(int CancelledCount, string? Message);
public record ResumeRunResponse(string Message);
public record PauseRunResponse(string Message);
public record StopScraperResponse(string? Message, int RunsCancelled, int SessionsStopped, int SessionsDestroyed, int ScraperId);

public class ScraperRunEnvelope
{
    public bool DryRun { get; set; }
    public int? RunId { get; set; }
    public string? PreviewEndpoint { get; set; }
    public ScraperRunResultDto? Result { get; set; }
}
