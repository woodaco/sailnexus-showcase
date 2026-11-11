using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Boat-listings search surface: natural-language, hybrid, similar, price
/// history, and search suggestions. Auth attributes are explicit per
/// endpoint so the Pro-gated semantic paths are visible without inspecting
/// a base partial.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingSearchController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly IBoatListingDetailsManager _boatListingDetails;
    private readonly ISemanticSearchMetricsService _metricsService;
    private readonly ILogger<BoatListingSearchController> _logger;

    public BoatListingSearchController(
        IBoatListingSearchManager boatListingSearch,
        IBoatListingDetailsManager boatListingDetails,
        ISemanticSearchMetricsService metricsService,
        ILogger<BoatListingSearchController> logger)
    {
        _boatListingSearch = boatListingSearch;
        _boatListingDetails = boatListingDetails;
        _metricsService = metricsService;
        _logger = logger;
    }

    [HttpPost("natural-language-search")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<NaturalLanguageSearchResult>>> ProcessNaturalLanguageSearch(
        [FromBody] NaturalLanguageSearchRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<NaturalLanguageSearchResult>.Unauthorized("User ID not found."));
            }

            var searchResult = await _boatListingSearch.ProcessNaturalLanguageSearchAsync(request.Query, userId, ct);

            _logger.LogInformation("Natural language search processed for user {UserId}: '{Query}' -> Confidence: {Confidence}",
                userId, request.Query, searchResult.Confidence);

            return Ok(ApiResponse<NaturalLanguageSearchResult>.Ok(searchResult, "Natural language search completed"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing natural language search: {Query}", request.Query);
            return StatusCode(500, ApiResponse<NaturalLanguageSearchResult>.InternalError("An error occurred while processing natural language search."));
        }
    }

    /// <summary>
    /// Hybrid search combining SQL keyword/filter search with semantic vector search.
    /// Uses reciprocal rank fusion to merge results.
    /// </summary>
    [HttpPost("hybrid-search")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<HybridSearchResponse>>> HybridSearch(
        [FromBody] HybridSearchRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _boatListingSearch.HybridSearchAsync(request, ct);
            return Ok(ApiResponse<HybridSearchResponse>.Ok(result, "Hybrid search completed"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing hybrid search: {Query}", request.Query);
            return StatusCode(500, ApiResponse<HybridSearchResponse>.InternalError("An error occurred while performing hybrid search."));
        }
    }

    /// <summary>
    /// Attribute a boat card click to a previously-logged hybrid search event for telemetry.
    /// The frontend calls this when a user clicks a result card on an AI search, using the
    /// <c>searchEventId</c> returned in <see cref="HybridSearchResponse"/>.
    /// Best-effort: failures return 204 rather than erroring the user-facing click flow.
    /// </summary>
    [HttpPost("semantic-search-events/{id:long}/click")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<IActionResult> RecordSemanticSearchClick(long id, [FromBody] SemanticSearchClickRequest request, CancellationToken ct = default)
    {
        if (request?.BoatId is null or <= 0)
        {
            return BadRequest("boatId is required");
        }
        await _metricsService.RecordClickAsync(id, request.BoatId);
        return NoContent();
    }

    [HttpGet("{id:int}/price-history")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<PriceHistoryDto>>>> GetPriceHistory(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            var priceHistory = await _boatListingDetails.GetPriceHistoryAsync(id, ct);
            var paged = priceHistory.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<PriceHistoryDto>>.Ok(paged, "Price history retrieved successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<PagedResult<PriceHistoryDto>>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting price history for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<PagedResult<PriceHistoryDto>>.InternalError("An error occurred while retrieving price history."));
        }
    }

    /// <summary>
    /// Get boats similar to the specified boat. Available to all authenticated
    /// users: the manager's content-based similarity fallback (make/year/price
    /// range filter + RecommendationEngine.FindSimilarBoats) runs without any
    /// Pro/Python dependency. The embedding-based semantic path only kicks in
    /// for Pro users when the Python semantic service is reachable.
    /// </summary>
    [HttpGet("{id:int}/similar")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatListingDto>>>> GetSimilarBoats(
        int id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            var similarBoats = await _boatListingSearch.GetSimilarBoatsAsync(id, ct);
            var paged = similarBoats.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<BoatListingDto>>.Ok(paged, "Similar boats retrieved successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<PagedResult<BoatListingDto>>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting similar boats for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<PagedResult<BoatListingDto>>.InternalError("An error occurred while retrieving similar boats."));
        }
    }

    [HttpGet("search-suggestions")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<SearchSuggestionDto>>>> GetSearchSuggestions(
        [FromQuery] string query,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
            {
                var emptyPaged = new List<SearchSuggestionDto>().ToPagedResult(page, pageSize);
                return Ok(ApiResponse<PagedResult<SearchSuggestionDto>>.Ok(emptyPaged, "Search suggestions retrieved successfully"));
            }

            var suggestions = await _boatListingSearch.GetSearchSuggestionsAsync(query, ct);
            var paged = suggestions.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<SearchSuggestionDto>>.Ok(paged, "Search suggestions retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting search suggestions");
            return StatusCode(500, ApiResponse<PagedResult<SearchSuggestionDto>>.InternalError("An error occurred while getting search suggestions"));
        }
    }
}
