using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.UrlClassification;
using SailNexus.Infrastructure;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.UrlClassification;

namespace SailNexus.Controllers.UrlClassification;

[ApiController]
[Route("api/url-classification")]
[Authorize]
public class UrlClassificationController : ApiControllerBase
{
    private readonly IUrlPatternLearningService _learningService;
    private readonly IUrlClassificationPatternRepository _repository;
    private readonly ILogger<UrlClassificationController> _logger;

    public UrlClassificationController(
        IUrlPatternLearningService learningService,
        IUrlClassificationPatternRepository repository,
        ILogger<UrlClassificationController> logger)
    {
        _learningService = learningService;
        _repository = repository;
        _logger = logger;
    }

    // ════════════════════════════════════════════════════════════════════
    // PYTHON-FACING ENDPOINTS (API key auth)
    // ════════════════════════════════════════════════════════════════════

    [HttpPost("outcome")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<UrlClassificationPatternDto>> RecordOutcome(
        [FromBody] UrlClassificationOutcomeDto dto)
    {
        if (dto is null || string.IsNullOrWhiteSpace(dto.Url))
        {
            return BadRequest(new { error = "url is required" });
        }

        try
        {
            var pattern = await _learningService.RecordOutcomeAsync(
                url: dto.Url,
                category: dto.Category,
                score: dto.Score,
                success: dto.Success,
                source: dto.Source ?? "python_scraper",
                precomputedTemplateHash: dto.TemplateHash,
                precomputedDomain: dto.Domain,
                precomputedTemplate: dto.Template);

            // Throwaway entity (non-normalizable URL) has Id == 0. Return
            // NoContent so the Python side doesn't try to cache it.
            if (pattern.Id == 0 && string.IsNullOrEmpty(pattern.TemplateHash))
            {
                return NoContent();
            }

            return Ok(MapToDto(pattern));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RecordOutcome failed for URL {Url}", dto.Url);
            return StatusCode(500, new { error = "Failed to record outcome" });
        }
    }

    /// <summary>
    /// Python worker fetches the full active pattern set on startup and
    /// whenever its in-process cache TTL expires (default 5 minutes).
    /// </summary>
    [HttpGet("patterns/bulk")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<List<UrlClassificationPatternDto>>> GetAllPatternsForPython()
    {
        try
        {
            var patterns = await _repository.GetAllActiveAsync();
            return Ok(patterns.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetAllPatternsForPython failed");
            return StatusCode(500, new { error = "Failed to list patterns" });
        }
    }

    [HttpGet("patterns/delta")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<List<UrlClassificationPatternDto>>> GetPatternsDeltaForPython(
        [FromQuery] DateTime since)
    {
        if (since == default)
        {
            return BadRequest(new { error = "since query parameter is required (ISO-8601 UTC)" });
        }

        try
        {
            var patterns = await _repository.GetUpdatedSinceAsync(since.ToUniversalTime());
            return Ok(patterns.Select(MapToDto).ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetPatternsDeltaForPython failed (since={Since})", since);
            return StatusCode(500, new { error = "Failed to fetch delta" });
        }
    }

    // ════════════════════════════════════════════════════════════════════
    // ADMIN ENDPOINTS (role auth)
    // ════════════════════════════════════════════════════════════════════

    [HttpGet("patterns")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<UrlClassificationPatternDto>>>> ListPatterns(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var patterns = await _repository.GetAllActiveAsync();
        return Ok(ApiResponse<PagedResult<UrlClassificationPatternDto>>.Ok(patterns.Select(MapToDto).ToPagedResult(page, pageSize)));
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static UrlClassificationPatternDto MapToDto(UrlClassificationPattern p) => new()
    {
        Id = p.Id,
        Domain = p.Domain,
        Template = p.Template,
        TemplateHash = p.TemplateHash,
        Category = p.Category,
        ScoreEma = p.ScoreEma,
        Confidence = p.Confidence,
        SupportCount = p.SupportCount,
        PositiveOutcomes = p.PositiveOutcomes,
        NegativeOutcomes = p.NegativeOutcomes,
        IsBlacklisted = p.IsBlacklisted,
        IsUserOverride = p.IsUserOverride,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt,
        LastObservedAt = p.LastObservedAt,
        StaleAfter = p.StaleAfter,
    };
}
