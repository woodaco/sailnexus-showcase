using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Enums;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// Deal-analysis surface for boat listings: top-deals leaderboard,
/// single-listing analysis, batch lookups, and CSV/Excel/PDF exports
/// (subscription-gated).
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingDealsController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingDealAnalysisManager _boatListingDealAnalysis;
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly IUserService _userService;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<BoatListingDealsController> _logger;

    public BoatListingDealsController(
        IBoatListingDealAnalysisManager boatListingDealAnalysis,
        IBoatListingSearchManager boatListingSearch,
        IUserService userService,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<BoatListingDealsController> logger)
    {
        _boatListingDealAnalysis = boatListingDealAnalysis;
        _boatListingSearch = boatListingSearch;
        _userService = userService;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
    }

    // Public market read (aggregate listing data, nothing per-user). Explicit so the
    // endpoint inventory has no un-annotated endpoints (S15).
    [HttpGet("top-deals")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TopDealDto>>), 200)]
    public async Task<ActionResult<ApiResponse<PagedResult<TopDealDto>>>> GetTopDeals(
        [FromQuery] int limit = 20,
        [FromQuery] decimal? minScore = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 200);
            var deals = await _boatListingDealAnalysis.GetTopDealsAsync(limit, minScore, ct);
            var paged = deals.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<TopDealDto>>.Ok(paged, "Top deals retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching top deals (limit {Limit}, minScore {MinScore})", limit, minScore);
            return StatusCode(500, ApiResponse<PagedResult<TopDealDto>>.InternalError("Failed to load top deals."));
        }
    }

    [HttpGet("{id:int}/deal-analysis")]
    [Authorize]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<DealAnalysisResult>>> GetDealAnalysis(int id, CancellationToken ct = default)
    {
        try
        {
            var analysis = await _boatListingDealAnalysis.GetDealAnalysisAsync(id, ct);
            return Ok(ApiResponse<DealAnalysisResult>.Ok(analysis, "Deal analysis retrieved successfully"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DealAnalysisResult>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating deal analysis for boat {BoatId}", id);
            return StatusCode(500, ApiResponse<DealAnalysisResult>.InternalError("An error occurred while generating deal analysis."));
        }
    }

    /// <summary>
    /// Batch deal-analysis lookup. Replaces the legacy per-listing N+1
    /// fan-out previously emitted by /app/deals (one GET per visible
    /// listing → up to 50 round-trips per page load). One auth check,
    /// one DB roundtrip, per-id access status so the UI can distinguish
    /// "your plan can't see this feature" from "no qualifying deals".
    /// </summary>
    [HttpPost("deal-analyses-batch")]
    [Authorize]
    [ProducesResponseType(typeof(ApiResponse<DealAnalysisBatchResponse>), 200)]
    public async Task<ActionResult<ApiResponse<DealAnalysisBatchResponse>>> GetDealAnalysesBatch(
        [FromBody] DealAnalysisBatchRequest request,
        CancellationToken ct = default)
    {
        if (request?.ListingIds == null)
        {
            return BadRequest(ApiResponse<DealAnalysisBatchResponse>.ValidationError("listingIds is required."));
        }

        const int MaxBatchSize = 100;
        if (request.ListingIds.Count > MaxBatchSize)
        {
            return BadRequest(ApiResponse<DealAnalysisBatchResponse>.ValidationError(
                $"listingIds exceeds maximum batch size of {MaxBatchSize}."));
        }

        var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return Unauthorized(ApiResponse<DealAnalysisBatchResponse>.Unauthorized("User not authenticated"));
        }

        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var tierAllowed = await _subscriptionEnforcement.CanUseAIFeaturesAsync(userId);

            var response = await _boatListingDealAnalysis.GetDealAnalysesBatchAsync(
                request.ListingIds,
                tierAllowed,
                ct);

            return Ok(ApiResponse<DealAnalysisBatchResponse>.Ok(response, "Deal analyses retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating batch deal analyses for {Count} listings",
                request.ListingIds.Count);
            return StatusCode(500, ApiResponse<DealAnalysisBatchResponse>.InternalError("An error occurred while generating deal analyses."));
        }
    }

    /// <summary>
    /// Export search results to various formats.
    /// CSV: BASIC+ SUBSCRIPTION REQUIRED
    /// Excel/PDF: PRO+ SUBSCRIPTION REQUIRED
    /// </summary>
    [HttpPost("export")]
    [Authorize]
    public async Task<ActionResult> ExportSearchResults(
        [FromBody] ExportRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(aspNetUserId))
            {
                return Unauthorized(new { error = "User not authenticated" });
            }

            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var format = request.Format;

            if (format == ExportFormat.Csv)
            {
                var canExportCsv = await _subscriptionEnforcement.CanExportCSVAsync(userId);
                if (!canExportCsv)
                {
                    _logger.LogInformation("User {UserId} blocked from CSV export - Basic+ subscription required", aspNetUserId);
                    return StatusCode(403, new
                    {
                        error = "CSV export requires a Basic, Pro, or Enterprise subscription",
                        feature = "export_csv",
                        suggestedPlan = "basic",
                        suggestedPlanName = "Basic",
                        upgradeUrl = "/checkout?plan=basic"
                    });
                }
            }
            else if (format == ExportFormat.Excel || format == ExportFormat.Pdf)
            {
                var canExportExcelPdf = await _subscriptionEnforcement.CanExportExcelPdfAsync(userId);
                if (!canExportExcelPdf)
                {
                    _logger.LogInformation("User {UserId} blocked from {Format} export - Pro+ subscription required", aspNetUserId, format);
                    return StatusCode(403, new
                    {
                        error = $"{format.ToString().ToUpper()} export requires a Pro or Enterprise subscription",
                        feature = "export_full",
                        suggestedPlan = "pro",
                        suggestedPlanName = "Pro",
                        upgradeUrl = "/checkout?plan=pro"
                    });
                }
            }
            else
            {
                return BadRequest("Unsupported export format. Use 'excel', 'csv', or 'pdf'.");
            }

            var fileBytes = await _boatListingSearch.ExportSearchResultsAsync(request, ct);

            string contentType;
            string fileName;

            switch (format)
            {
                case ExportFormat.Excel:
                    contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    fileName = $"boat-search-results-{DateTime.Now:yyyyMMdd}.xlsx";
                    break;
                case ExportFormat.Csv:
                    contentType = "text/csv";
                    fileName = $"boat-search-results-{DateTime.Now:yyyyMMdd}.csv";
                    break;
                case ExportFormat.Pdf:
                    contentType = "application/pdf";
                    fileName = $"boat-search-results-{DateTime.Now:yyyyMMdd}.pdf";
                    break;
                default:
                    return BadRequest("Unsupported export format. Use 'excel', 'csv', or 'pdf'.");
            }

            return File(fileBytes, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting search results: {@Request}", request);
            return StatusCode(500, "An error occurred while exporting search results.");
        }
    }
}
