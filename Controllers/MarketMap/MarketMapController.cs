using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.MarketMap;
using SailNexus.Managers.Abstract;
using SailNexus.Services;

namespace SailNexus.Controllers.MarketMap;

/// <summary>
/// HTTP surface for /app/market-map. Lean controller — every endpoint is a
/// one-line delegation to <see cref="IMarketMapManager"/>.
/// </summary>
[ApiController]
[Authorize]
[Route("api/marketmap")]
public sealed class MarketMapController : ControllerBase
{
    private readonly IMarketMapManager _marketMap;
    private readonly IUserService _users;
    private readonly ILogger<MarketMapController> _logger;

    public MarketMapController(
        IMarketMapManager marketMap,
        IUserService users,
        ILogger<MarketMapController> logger)
    {
        _marketMap = marketMap ?? throw new ArgumentNullException(nameof(marketMap));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet("segments")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<MarketSegmentSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketSegmentSummaryDto>>>> GetSegments(
        [FromQuery] SegmentSearchQuery query,
        CancellationToken cancellationToken)
    {
        var result = await _marketMap.GetSegmentsAsync(query, cancellationToken);
        return Ok(ApiResponse<PagedResult<MarketSegmentSummaryDto>>.Ok(result));
    }

    [HttpGet("segments/{segmentId}")]
    [ProducesResponseType(typeof(SegmentDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<SegmentDetailDto>>> GetSegment(
        [FromRoute] string segmentId,
        CancellationToken cancellationToken)
    {
        var detail = await _marketMap.GetSegmentDetailAsync(segmentId, cancellationToken);
        return detail is null
            ? NotFound(ApiResponse<SegmentDetailDto>.NotFound($"Segment {segmentId} not found."))
            : Ok(ApiResponse<SegmentDetailDto>.Ok(detail));
    }

    [HttpGet("segments/{segmentId}/boats")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<SegmentBoatDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedResult<SegmentBoatDto>>>> GetSegmentBoats(
        [FromRoute] string segmentId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] bool outliersFirst = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _marketMap.GetSegmentBoatsAsync(segmentId, page, pageSize, outliersFirst, cancellationToken);
        return Ok(ApiResponse<PagedResult<SegmentBoatDto>>.Ok(result));
    }

    [HttpGet("boats/{boatId:int}/segment")]
    [ProducesResponseType(typeof(BoatSegmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<BoatSegmentDto>>> GetBoatSegment(
        [FromRoute] int boatId,
        CancellationToken cancellationToken)
    {
        var dto = await _marketMap.GetBoatSegmentAsync(boatId, cancellationToken);
        return dto is null
            ? NotFound(ApiResponse<BoatSegmentDto>.NotFound($"Boat {boatId} segment not found."))
            : Ok(ApiResponse<BoatSegmentDto>.Ok(dto));
    }

    [HttpGet("boats/{boatId:int}/neighbors")]
    [ProducesResponseType(typeof(IReadOnlyList<NearestNeighborDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<NearestNeighborDto>>>> GetNeighbors(
        [FromRoute] int boatId,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var neighbors = await _marketMap.GetNearestNeighborsAsync(boatId, limit, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<NearestNeighborDto>>.Ok(neighbors));
    }

    [HttpGet("favorites/segments")]
    [ProducesResponseType(typeof(IReadOnlyList<FavoriteSegmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FavoriteSegmentDto>>>> GetFavoriteSegments(
        CancellationToken cancellationToken)
    {
        var userId = await ResolveBusinessUserIdAsync();
        if (userId is null) return Forbid();

        var segments = await _marketMap.GetFavoriteSegmentsAsync(userId.Value, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<FavoriteSegmentDto>>.Ok(segments));
    }

    [HttpGet("favorites/outliers")]
    [ProducesResponseType(typeof(IReadOnlyList<SegmentBoatDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SegmentBoatDto>>>> GetFavoriteOutliers(
        [FromQuery] int limit = 3,
        CancellationToken cancellationToken = default)
    {
        var userId = await ResolveBusinessUserIdAsync();
        if (userId is null) return Forbid();

        var outliers = await _marketMap.GetFavoriteOutliersAsync(userId.Value, limit, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SegmentBoatDto>>.Ok(outliers));
    }

    [HttpPost("recluster")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    [ProducesResponseType(typeof(ReclusterResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<ReclusterResponse>>> Recluster(
        [FromBody] ReclusterRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(ApiResponse<ReclusterResponse>.ValidationError("Request body required."));
        }

        var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var response = await _marketMap.TriggerReclusterAsync(request, aspNetUserId, cancellationToken);
        return AcceptedAtAction(nameof(GetSegments), ApiResponse<ReclusterResponse>.Ok(response));
    }

    private async Task<int?> ResolveBusinessUserIdAsync()
    {
        var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId)) return null;

        // IUserService.GetUserIdAsync returns the business User.Id (int) given
        // the AspNetUserId (string). Centralized in IUserService so this
        // controller doesn't touch the dual-context plumbing directly.
        return await _users.GetUserIdAsync(aspNetUserId);
    }
}
