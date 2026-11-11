using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Aggregate market intelligence + filter metadata for the listings UI:
/// market stats summary, gated market analysis, and filter-option lookups.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingStatsController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingMarketManager _boatListingMarket;
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly ILogger<BoatListingStatsController> _logger;

    public BoatListingStatsController(
        IBoatListingMarketManager boatListingMarket,
        IBoatListingSearchManager boatListingSearch,
        ILogger<BoatListingStatsController> logger)
    {
        _boatListingMarket = boatListingMarket;
        _boatListingSearch = boatListingSearch;
        _logger = logger;
    }

    // Public market read (aggregate listing data, nothing per-user). Explicit so the
    // endpoint inventory has no un-annotated endpoints (S15).
    [HttpGet("market-stats")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<MarketStatsResponse>>> GetMarketStats(CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetMarketStats called");

            var marketStats = await _boatListingMarket.GetMarketStatsAsync(ct);

            _logger.LogDebug("Returning market stats with {TotalListings} total listings", marketStats.TotalListings);

            return Ok(ApiResponse<MarketStatsResponse>.Ok(marketStats, "Market statistics retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market statistics");
            return StatusCode(500, ApiResponse<MarketStatsResponse>.InternalError("An error occurred while retrieving market statistics."));
        }
    }

    [HttpPost("market-analysis")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<MarketAnalysisResult>>> GetMarketAnalysis([FromBody] MarketAnalysisRequest request, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("GetMarketAnalysis called with request: {@Request}", request);

            var analysis = await _boatListingMarket.GetMarketAnalysisAsync(request, ct);

            _logger.LogDebug("Returning market analysis with {TotalListings} total listings", analysis.TotalListings);

            return Ok(ApiResponse<MarketAnalysisResult>.Ok(analysis, "Market analysis retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market analysis: {@Request}", request);
            return StatusCode(500, ApiResponse<MarketAnalysisResult>.InternalError("An error occurred while retrieving market analysis."));
        }
    }

    // Public market read (aggregate listing data, nothing per-user). Explicit so the
    // endpoint inventory has no un-annotated endpoints (S15).
    [HttpGet("filter-options")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<FilterOptionsDto>>> GetFilterOptions(CancellationToken ct = default)
    {
        try
        {
            var filterOptions = await _boatListingSearch.GetFilterOptionsAsync(ct);
            return Ok(ApiResponse<FilterOptionsDto>.Ok(filterOptions, "Filter options retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving filter options");
            return StatusCode(500, ApiResponse<FilterOptionsDto>.InternalError("An error occurred while retrieving filter options."));
        }
    }
}
