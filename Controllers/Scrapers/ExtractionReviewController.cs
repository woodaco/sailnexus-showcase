using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Filters;
using SailNexus.Managers.Abstract;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Scrapers;

[ApiController]
[Route("api/extraction-reviews")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class ExtractionReviewController : ApiControllerBase
{
    private readonly IExtractionReviewManager _reviewManager;
    private readonly ILogger<ExtractionReviewController> _logger;

    public ExtractionReviewController(
        IExtractionReviewManager reviewManager,
        ILogger<ExtractionReviewController> logger)
    {
        _reviewManager = reviewManager;
        _logger = logger;
    }

    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractionReviewListItemDto>>>> GetPending(
        [FromQuery] ExtractionReviewFilterRequest filter)
    {
        var result = await _reviewManager.GetPendingReviewsAsync(filter);
        return Ok(ApiResponse<PagedResult<ExtractionReviewListItemDto>>.Ok(result));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtractionReviewListItemDto>>>> GetAll(
        [FromQuery] ExtractionReviewFilterRequest filter)
    {
        var result = await _reviewManager.GetReviewsAsync(filter);
        return Ok(ApiResponse<PagedResult<ExtractionReviewListItemDto>>.Ok(result));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewDto>>> GetById(int id)
    {
        var review = await _reviewManager.GetReviewByIdAsync(id);

        if (review == null)
            return NotFound(ApiResponse<ExtractionReviewDto>.NotFound($"Extraction review {id} not found."));

        return Ok(ApiResponse<ExtractionReviewDto>.Ok(review));
    }

    [HttpGet("by-capture/{captureId:int}")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewDto>>> GetByCaptureId(int captureId)
    {
        var review = await _reviewManager.GetReviewByCaptureIdAsync(captureId);

        if (review == null)
            return NotFound(ApiResponse<ExtractionReviewDto>.NotFound($"Extraction review for capture {captureId} not found."));

        return Ok(ApiResponse<ExtractionReviewDto>.Ok(review));
    }

    [HttpPost("{id:int}/approve")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewDto>>> Approve(
        int id,
        [FromBody] ApproveExtractionRequest request)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized(ApiResponse<ExtractionReviewDto>.Unauthorized());

        try
        {
            var result = await _reviewManager.ApproveAsync(id, userId.Value, request);
            return Ok(ApiResponse<ExtractionReviewDto>.Ok(result));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<ExtractionReviewDto>.NotFound($"Extraction review {id} not found."));
        }
    }

    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewDto>>> Reject(
        int id,
        [FromBody] RejectExtractionRequest request)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized(ApiResponse<ExtractionReviewDto>.Unauthorized());

        try
        {
            var result = await _reviewManager.RejectAsync(id, userId.Value, request);
            return Ok(ApiResponse<ExtractionReviewDto>.Ok(result));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<ExtractionReviewDto>.NotFound($"Extraction review {id} not found."));
        }
    }

    [HttpPost("{id:int}/edit")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewDto>>> EditFields(
        int id,
        [FromBody] EditExtractionRequest request)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized(ApiResponse<ExtractionReviewDto>.Unauthorized());

        try
        {
            var result = await _reviewManager.EditFieldsAsync(id, userId.Value, request);
            return Ok(ApiResponse<ExtractionReviewDto>.Ok(result));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<ExtractionReviewDto>.NotFound($"Extraction review {id} not found."));
        }
    }

    [HttpPost("bulk-approve")]
    public async Task<ActionResult<ApiResponse<BulkActionResult>>> BulkApprove(
        [FromBody] BulkReviewRequest request)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized(ApiResponse<BulkActionResult>.Unauthorized());

        var count = await _reviewManager.BulkApproveAsync(
            request.ReviewIds,
            userId.Value,
            request.Notes,
            request.PromoteToFixtures);

        return Ok(ApiResponse<BulkActionResult>.Ok(new BulkActionResult { AffectedCount = count }));
    }

    [HttpPost("bulk-reject")]
    public async Task<ActionResult<ApiResponse<BulkActionResult>>> BulkReject(
        [FromBody] BulkReviewRequest request)
    {
        var userId = await GetCurrentUserIdAsync();
        if (userId == null)
            return Unauthorized(ApiResponse<BulkActionResult>.Unauthorized());

        if (string.IsNullOrEmpty(request.Notes))
            return BadRequest(ApiResponse<BulkActionResult>.ValidationError("Notes are required for rejection"));

        var count = await _reviewManager.BulkRejectAsync(request.ReviewIds, userId.Value, request.Notes);

        return Ok(ApiResponse<BulkActionResult>.Ok(new BulkActionResult { AffectedCount = count }));
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<ExtractionReviewStatsDto>>> GetStats([FromQuery] DateTime? fromDate)
    {
        var stats = await _reviewManager.GetStatsAsync(fromDate);
        return Ok(ApiResponse<ExtractionReviewStatsDto>.Ok(stats));
    }

    [HttpGet("learned-rules/{domain}")]    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<LearnedRulesResponse>> GetLearnedRulesForDomain(string domain)
    {
        var response = await _reviewManager.GetLearnedRulesForDomainAsync(domain);
        return Ok(response);
    }

    [HttpPost]    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ExtractionReviewDto>> Create([FromBody] CreateReviewRequest request)
    {
        var review = await _reviewManager.ProcessAutoApprovalAsync(
            request.ExtractionCaptureId,
            request.QualityScore,
            request.QualityLevel,
            request.FlaggedFieldsJson);

        if (review == null)
            return BadRequest("Failed to create review");

        return CreatedAtAction(nameof(GetById), new { id = review.Id }, review);
    }

    private async Task<int?> GetCurrentUserIdAsync()
    {
        var aspNetUserId = GetCurrentUserId();
        return await _reviewManager.GetCurrentUserIdAsync(aspNetUserId);
    }
}

public class BulkReviewRequest
{
    public required List<int> ReviewIds { get; set; }
    public string? Notes { get; set; }

    public bool PromoteToFixtures { get; set; }
}

public class BulkActionResult
{
    public int AffectedCount { get; set; }
}

public class CreateReviewRequest
{
    public int ExtractionCaptureId { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = "UNKNOWN";
    public string? FlaggedFieldsJson { get; set; }
}

