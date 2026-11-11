using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services.Listings;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Core boat-listings resource: list, get, view-tracking, compare,
/// nearby search, and recommendations. Search/AI/Deals/Inquiries/Watch/Stats
/// live in their own per-resource controllers under <c>Controllers/Boats/</c>.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingsController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly IBoatListingDetailsManager _boatListingDetails;
    private readonly IBoatListingComparisonManager _boatListingComparison;
    private readonly IBoatListingRecommendationsManager _boatListingRecommendations;
    private readonly IDashboardManager _dashboardManager;
    private readonly IListingViewerResolver _viewerResolver;
    private readonly ILogger<BoatListingsController> _logger;

    public BoatListingsController(
        IBoatListingSearchManager boatListingSearch,
        IBoatListingDetailsManager boatListingDetails,
        IBoatListingComparisonManager boatListingComparison,
        IBoatListingRecommendationsManager boatListingRecommendations,
        IDashboardManager dashboardManager,
        IListingViewerResolver viewerResolver,
        ILogger<BoatListingsController> logger)
    {
        _boatListingSearch = boatListingSearch;
        _boatListingDetails = boatListingDetails;
        _boatListingComparison = boatListingComparison;
        _boatListingRecommendations = boatListingRecommendations;
        _dashboardManager = dashboardManager;
        _viewerResolver = viewerResolver;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatListingDto>>>> GetBoats(
        [FromQuery] BoatListingSearchRequest searchRequest,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetBoats called with searchRequest: {@SearchRequest}", searchRequest);

            var result = await _boatListingSearch.GetBoatsAsync(searchRequest, ct);

            _logger.LogDebug("Returning result with {ItemCount} items, TotalCount: {TotalCount}",
                result.Items.Count, result.TotalCount);

            return Ok(ApiResponse<PagedResult<BoatListingDto>>.Ok(result, "Listings retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boats with search request: {@SearchRequest}", searchRequest);
            return StatusCode(500, ApiResponse<PagedResult<BoatListingDto>>.InternalError("An error occurred while retrieving boats."));
        }
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BoatListingDetailDto>>> GetBoat(int id, [FromQuery] string? userLocation = null, CancellationToken ct = default)
    {
        try
        {
            // S22 (FIND-085): a Pending/Rejected submission is 404 unless the caller is its
            // submitter or a moderator.
            var viewer = await _viewerResolver.ResolveAsync(User, ct);
            var detailDto = await _boatListingDetails.GetBoatByIdAsync(id, userLocation, viewer, ct);

            if (detailDto == null)
            {
                return NotFound(ApiResponse<BoatListingDetailDto>.NotFound($"Boat listing with ID {id} not found."));
            }

            return Ok(ApiResponse<BoatListingDetailDto>.Ok(detailDto, "Boat listing retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat with ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatListingDetailDto>.InternalError("An error occurred while retrieving the boat."));
        }
    }

    [HttpGet("details/{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BoatListingDto>>> GetBoatDetails(int id, CancellationToken ct = default)
    {
        try
        {
            var viewer = await _viewerResolver.ResolveAsync(User, ct);
            var boat = await _boatListingDetails.GetBoatDetailsAsync(id, viewer, ct);

            if (boat == null)
            {
                return NotFound(ApiResponse<BoatListingDto>.NotFound($"Boat listing with ID {id} not found."));
            }

            return Ok(ApiResponse<BoatListingDto>.Ok(boat, "Boat details retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving boat details for ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatListingDto>.InternalError("An error occurred while retrieving boat details."));
        }
    }

    [HttpPost("{id:int}/view")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> RecordBoatView(int id, CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? User.FindFirst("sub")?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse.Unauthorized("User not authenticated"));
            }

            await _dashboardManager.RecordBoatViewAsync(userId, id);
            return Ok(ApiResponse.Ok("View recorded successfully"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording view for listing {ListingId}", id);
            return StatusCode(500, ApiResponse.InternalError("An error occurred while recording the view."));
        }
    }

    [HttpPost("compare")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<BoatListingComparisonResult>>> CompareBoats(
        [FromBody] BoatListingComparisonRequest request,
        CancellationToken ct = default)
    {
        if (request.BoatIds is null || request.BoatIds.Count == 0)
        {
            return BadRequest(ApiResponse<BoatListingComparisonResult>.ValidationError("At least one boat ID is required."));
        }

        if (request.BoatIds.Count > BoatListingComparisonRequest.MaxComparisonBoats)
        {
            return BadRequest(ApiResponse<BoatListingComparisonResult>.ValidationError(
                $"A maximum of {BoatListingComparisonRequest.MaxComparisonBoats} boats may be compared at once. Received {request.BoatIds.Count}."));
        }

        try
        {
            var comparison = await _boatListingComparison.CompareBoatsAsync(request, ct);
            return Ok(ApiResponse<BoatListingComparisonResult>.Ok(comparison, "Comparison completed successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatListingComparisonResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing boats: {@Request}", request);
            return StatusCode(500, ApiResponse<BoatListingComparisonResult>.InternalError("An error occurred while comparing boats."));
        }
    }

    [HttpGet("nearby")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatListingDto>>>> GetNearbyBoats(
        [FromQuery] double latitude,
        [FromQuery] double longitude,
        [FromQuery] int radiusKm = 100,
        [FromQuery] int maxResults = 200,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            maxResults = Math.Clamp(maxResults, 1, 500);
            var nearbyBoats = await _boatListingDetails.GetNearbyBoatsAsync(latitude, longitude, radiusKm, maxResults, ct);
            var paged = nearbyBoats.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<BoatListingDto>>.Ok(paged, "Nearby boats retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding nearby boats for coordinates: {Lat}, {Lng}", latitude, longitude);
            return StatusCode(500, ApiResponse<PagedResult<BoatListingDto>>.InternalError("An error occurred while finding nearby boats."));
        }
    }

    [HttpPost("recommendations")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatListingDto>>>> GetRecommendations(
        [FromBody] RecommendationRequest request,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<PagedResult<BoatListingDto>>.Unauthorized("User ID not found."));
            }

            var recommendations = await _boatListingRecommendations.GetRecommendationsAsync(request, userId, ct);
            var paged = recommendations.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<BoatListingDto>>.Ok(paged, "Recommendations retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating recommendations: {@Request}", request);
            return StatusCode(500, ApiResponse<PagedResult<BoatListingDto>>.InternalError("An error occurred while generating recommendations."));
        }
    }
}
