using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Services.Extraction;

namespace SailNexus.Controllers.Scrapers;

[ApiController]
[Route("api/extraction-captures")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ExtractionCaptureController : ControllerBase
{
    private readonly IExtractionPipelineCaptureService _captureService;
    private readonly IDomReplayCaptureService _domReplayService;
    private readonly IFixturePipelineRunService _pipelineRunService;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ExtractionCaptureController> _logger;

    public ExtractionCaptureController(
        IExtractionPipelineCaptureService captureService,
        IDomReplayCaptureService domReplayService,
        IFixturePipelineRunService pipelineRunService,
        SailboatNexusContext context,
        ILogger<ExtractionCaptureController> logger)
    {
        _captureService = captureService ?? throw new ArgumentNullException(nameof(captureService));
        _domReplayService = domReplayService ?? throw new ArgumentNullException(nameof(domReplayService));
        _pipelineRunService = pipelineRunService ?? throw new ArgumentNullException(nameof(pipelineRunService));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractionPipelineCaptureListDto>>>> GetCaptures([FromQuery] ExtractionCaptureFilterRequest filter)
    {
        try
        {
            var result = await _captureService.GetFilteredAsync(filter);
            return Ok(ApiResponse<PagedResult<ExtractionPipelineCaptureListDto>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting extraction captures");
            return StatusCode(500, new { error = "Failed to retrieve captures" });
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ExtractionPipelineCaptureDto>> GetCapture(int id)
    {
        try
        {
            var capture = await _captureService.GetByIdAsync(id);
            if (capture == null)
                return NotFound(new { error = $"Capture {id} not found" });

            return Ok(capture);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve capture" });
        }
    }

    [HttpGet("by-run/{scraperRunId}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractionPipelineCaptureListDto>>>> GetByScraperRun(
        int scraperRunId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        try
        {
            var captures = await _captureService.GetByScraperRunIdAsync(scraperRunId);
            return Ok(ApiResponse<PagedResult<ExtractionPipelineCaptureListDto>>.Ok(captures.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting captures for run {RunId}", scraperRunId);
            return StatusCode(500, new { error = "Failed to retrieve captures" });
        }
    }

    [HttpGet("{captureId}/steps/{stepNumber}")]
    public async Task<ActionResult<ExtractionPipelineStepDto>> GetStep(int captureId, int stepNumber)
    {
        try
        {
            var step = await _captureService.GetStepDetailAsync(captureId, stepNumber);
            if (step == null)
                return NotFound(new { error = $"Step {stepNumber} not found in capture {captureId}" });

            return Ok(step);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting step {StepNumber} for capture {CaptureId}", stepNumber, captureId);
            return StatusCode(500, new { error = "Failed to retrieve step" });
        }
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ExtractionCaptureStatsDto>> GetStats([FromQuery] DateTime? fromDate = null)
    {
        try
        {
            var stats = await _captureService.GetStatsAsync(fromDate);
            return Ok(stats);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting extraction stats");
            return StatusCode(500, new { error = "Failed to retrieve stats" });
        }
    }

    [HttpGet("compare/{captureId1}/{captureId2}")]
    public async Task<ActionResult<ExtractionCaptureComparisonDto>> CompareCaptures(int captureId1, int captureId2)
    {
        try
        {
            var comparison = await _captureService.CompareCaptures(captureId1, captureId2);
            if (comparison == null)
                return NotFound(new { error = "One or both captures not found" });

            return Ok(comparison);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing captures {Id1} and {Id2}", captureId1, captureId2);
            return StatusCode(500, new { error = "Failed to compare captures" });
        }
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ExtractionPipelineCaptureDto>> CreateCapture([FromBody] CreateExtractionPipelineCaptureRequest request)
    {
        try
        {
            var capture = await _captureService.CreateFromRequestAsync(request);
            if (capture == null)
                return StatusCode(500, "Failed to create extraction capture");

            _logger.LogInformation("Created extraction capture {CaptureId} for run {RunId}",
                capture.Id, request.ScraperRunId);

            return CreatedAtAction(nameof(GetCapture), new { id = capture.Id }, capture);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating extraction capture for run {RunId}", request.ScraperRunId);
            return StatusCode(500, new { error = "Failed to create capture" });
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteCapture(int id)
    {
        try
        {
            var existing = await _captureService.GetByIdAsync(id);
            if (existing == null)
                return NotFound(new { error = "Capture not found" });

            await _captureService.DeleteAsync(id);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to delete capture" });
        }
    }

    [HttpPost("bulk-delete")]
    public async Task<ActionResult> BulkDeleteCaptures([FromBody] BulkDeleteCapturesRequest request)
    {
        try
        {
            var filter = new ExtractionCaptureFilterRequest
            {
                ToDate = request.OlderThan,
                Domain = request.Domain,
                ExtractionSuccess = request.OnlyFailed ? false : null,
            };

            var deletedCount = await _captureService.BulkDeleteAsync(filter, maxCount: 1000);
            _logger.LogInformation("Bulk deleted {Count} captures", deletedCount);
            return Ok(ApiResponse<BulkDeleteCapturesResponse>.Ok(new BulkDeleteCapturesResponse(deletedCount)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk deleting captures");
            return StatusCode(500, new { error = "Failed to bulk delete captures" });
        }
    }


    [HttpGet("{id}/dom-replay")]
    public async Task<ActionResult<DomReplayCaptureMinimalDto>> GetDomReplay(int id)
    {
        try
        {
            var domReplay = await _domReplayService.GetMinimalByCaptureIdAsync(id);
            if (domReplay == null)
                return NotFound(new { error = "No DOM replay capture found for this extraction" });

            return Ok(domReplay);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting DOM replay for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve DOM replay" });
        }
    }

    [HttpGet("{id}/screenshot")]
    public async Task<ActionResult<ApiResponse<ScreenshotResponse>>> GetScreenshot(int id)
    {
        try
        {
            var screenshot = await _domReplayService.GetScreenshotAsync(id);
            if (screenshot == null)
                return NotFound(new { error = "No screenshot found" });

            return Ok(ApiResponse<ScreenshotResponse>.Ok(new ScreenshotResponse(screenshot)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting screenshot for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve screenshot" });
        }
    }

    [HttpGet("{id}/thumbnail")]
    public async Task<ActionResult<ApiResponse<ThumbnailResponse>>> GetThumbnail(int id)
    {
        try
        {
            var thumbnail = await _domReplayService.GetThumbnailAsync(id);
            if (thumbnail == null)
                return NotFound(new { error = "No thumbnail found" });

            return Ok(ApiResponse<ThumbnailResponse>.Ok(new ThumbnailResponse(thumbnail)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting thumbnail for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve thumbnail" });
        }
    }

    [HttpGet("{id}/html")]
    public async Task<ActionResult> GetHtml(int id)
    {
        try
        {
            // Serve the annotated variant so the Replay Viewer's Strategy-0
            // fast path (data-sdfi-field) fires reliably, even for elements
            // the Python scrape-time tracker missed.
            var html = await _domReplayService.GetAnnotatedHtmlAsync(id);
            if (html == null)
                return NotFound(new { error = "No HTML found" });

            return this.SafeHtmlContent(html);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting HTML for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve HTML" });
        }
    }

    [HttpGet("{id}/elements")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractedElementDto>>>> GetElements(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        try
        {
            var elements = await _domReplayService.GetElementsAsync(id);
            return Ok(ApiResponse<PagedResult<ExtractedElementDto>>.Ok(elements.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting elements for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve elements" });
        }
    }

    [HttpGet("{id}/elements/flagged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractedElementDto>>>> GetFlaggedElements(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        try
        {
            var elements = await _domReplayService.GetFlaggedElementsAsync(id);
            return Ok(ApiResponse<PagedResult<ExtractedElementDto>>.Ok(elements.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting flagged elements for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to retrieve flagged elements" });
        }
    }

    [HttpGet("{captureId}/elements/by-field/{fieldName}")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractedElementDto>>>> GetElementsByField(
        int captureId,
        string fieldName,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100)
    {
        try
        {
            var elements = await _domReplayService.GetElementsByFieldAsync(captureId, fieldName);
            return Ok(ApiResponse<PagedResult<ExtractedElementDto>>.Ok(elements.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting elements by field");
            return StatusCode(500, new { error = "Failed to retrieve elements" });
        }
    }

    [HttpPut("{captureId}/elements/{elementId}/correction")]
    public async Task<ActionResult> UpdateElementCorrection(int captureId, int elementId, [FromBody] UpdateElementCorrectionRequest request)
    {
        try
        {
            await _domReplayService.UpdateElementCorrectionAsync(elementId, request.CorrectedValue);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating element correction");
            return StatusCode(500, new { error = "Failed to update correction" });
        }
    }

    [HttpPost("dom-replay")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<DomReplayCaptureDto>> CreateDomReplay([FromBody] CreateDomReplayCaptureRequest request)
    {
        try
        {
            var domReplay = await _domReplayService.CreateAsync(request);

            _logger.LogInformation("Created DOM replay capture {Id} for extraction {CaptureId}",
                domReplay.Id, request.ExtractionCaptureId);

            return CreatedAtAction(nameof(GetDomReplay), new { id = request.ExtractionCaptureId }, domReplay);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating DOM replay for capture {CaptureId}", request.ExtractionCaptureId);
            return ScraperErrorResults.ServerError(HttpContext, "Failed to create DOM replay");
        }
    }

    [HttpGet("{id}/has-dom-replay")]
    public async Task<ActionResult<ApiResponse<HasDomReplayResponse>>> HasDomReplay(int id)
    {
        try
        {
            var hasDomReplay = await _domReplayService.HasDomReplayAsync(id);
            return Ok(ApiResponse<HasDomReplayResponse>.Ok(new HasDomReplayResponse(hasDomReplay)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking DOM replay for capture {CaptureId}", id);
            return StatusCode(500, new { error = "Failed to check DOM replay" });
        }
    }


    /// <summary>
    /// Receive pipeline run status update from Python service.
    /// Persists pipeline state to database for audit trail and broadcasts via SignalR.
    /// </summary>
    [HttpPost("pipeline-run-status")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<IActionResult> UpdatePipelineRunStatus(
        [FromBody] PipelineRunStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var existing = await _pipelineRunService.UpsertAndBroadcastAsync(request, cancellationToken);
            return Ok(ApiResponse<PipelineRunStatusResponse>.Ok(new PipelineRunStatusResponse(existing.Id)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating pipeline run status");
            return ScraperErrorResults.ServerErrorEnvelope(HttpContext, "Failed to update pipeline run status");
        }
    }

    [HttpGet("pipeline-runs")]
    public async Task<ActionResult<ApiResponse<PagedResult<Models.Scrapers.FixturePipelineRun>>>> GetPipelineRuns(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        try
        {
            var query = _context.FixturePipelineRuns.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(status))
                query = query.Where(r => r.Status == status);

            var total = await query.CountAsync();
            var runs = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return Ok(ApiResponse<PagedResult<Models.Scrapers.FixturePipelineRun>>.Ok(PagedResult<Models.Scrapers.FixturePipelineRun>.Create(runs, total, page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pipeline runs");
            return ScraperErrorResults.ServerError(HttpContext, "Failed to retrieve pipeline runs");
        }
    }

    [HttpGet("pipeline-runs/latest")]
    public async Task<IActionResult> GetLatestPipelineRun()
    {
        try
        {
            var latest = await _context.FixturePipelineRuns
                .AsNoTracking()
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync();

            if (latest == null)
                return NotFound(new { message = "No pipeline runs found" });

            return Ok(latest);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting latest pipeline run");
            return ScraperErrorResults.ServerError(HttpContext, "Failed to retrieve latest pipeline run");
        }
    }
}

public class BulkDeleteCapturesRequest
{
    public DateTime? OlderThan { get; set; }
    public string? Domain { get; set; }
    public bool OnlyFailed { get; set; }
}

public class UpdateElementCorrectionRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    public string CorrectedValue { get; set; } = string.Empty;
}

public record BulkDeleteCapturesResponse(int DeletedCount);
public record ScreenshotResponse(string ScreenshotBase64);
public record ThumbnailResponse(string ThumbnailBase64);
public record HasDomReplayResponse(bool HasDomReplay);
public record PipelineRunStatusResponse(int Id);
