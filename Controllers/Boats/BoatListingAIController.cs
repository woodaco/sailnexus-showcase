using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// AI-driven analysis endpoints for an individual boat listing:
/// condition analysis, negotiation strategy, authenticity check. All
/// endpoints require Pro+ (or admin). The longer-running orchestrated
/// AI bundle pipeline lives in <see cref="BoatAIAnalysisController"/>
/// (under <c>/api/boats</c>); this controller covers the synchronous
/// per-listing AI calls that are part of the listings surface.
/// </summary>
[ApiController]
[Route("api/listings")]
public class BoatListingAIController : ApiControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingAIAnalysisManager _boatListingAI;
    private readonly ILogger<BoatListingAIController> _logger;

    public BoatListingAIController(
        IBoatListingAIAnalysisManager boatListingAI,
        ILogger<BoatListingAIController> logger)
    {
        _boatListingAI = boatListingAI;
        _logger = logger;
    }

    [HttpPost("{id:int}/condition-analysis")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatConditionAnalysis>>> AnalyzeBoatCondition(
        int id,
        [FromBody] ConditionAnalysisRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var analysis = await _boatListingAI.AnalyzeBoatConditionAsync(id, request.ImageUrls, request.Description, ct);

            _logger.LogInformation("Condition analysis completed for boat {BoatId} with score {Score}",
                id, analysis.ConditionScore);

            return Ok(ApiResponse<BoatConditionAnalysis>.Ok(analysis, "Condition analysis completed"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatConditionAnalysis>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing boat condition for ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatConditionAnalysis>.InternalError("An error occurred while analyzing boat condition."));
        }
    }

    [HttpPost("{id:int}/negotiation-strategy")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<NegotiationStrategy>>> GenerateNegotiationStrategy(
        int id,
        [FromBody] NegotiationStrategyRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var strategy = await _boatListingAI.GenerateNegotiationStrategyAsync(id, request.MarketValue, ct);

            _logger.LogInformation("Negotiation strategy generated for boat {BoatId} - Target: ${TargetPrice:N0}",
                id, strategy.TargetPrice);

            return Ok(ApiResponse<NegotiationStrategy>.Ok(strategy, "Negotiation strategy generated"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<NegotiationStrategy>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating negotiation strategy for boat ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<NegotiationStrategy>.InternalError("An error occurred while generating negotiation strategy."));
        }
    }

    [HttpPost("compare/analysis")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<BoatListingComparisonAnalysis>>> GenerateComparisonAnalysis(
        [FromBody] ComparisonAnalysisRequest request,
        CancellationToken ct = default)
    {
        if (request?.BoatIds is null || request.BoatIds.Count == 0)
        {
            return BadRequest(ApiResponse<BoatListingComparisonAnalysis>.ValidationError("At least two boat IDs are required."));
        }

        try
        {
            var analysis = await _boatListingAI.GenerateComparisonAnalysisAsync(request.BoatIds, ct);

            _logger.LogInformation("AI comparison analysis generated for {Count} listings: {BoatIds}",
                request.BoatIds.Count, string.Join(",", request.BoatIds));

            return Ok(ApiResponse<BoatListingComparisonAnalysis>.Ok(analysis, "Comparison analysis generated"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<BoatListingComparisonAnalysis>.ValidationError(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "AI comparison analysis unavailable for {BoatIds}", string.Join(",", request.BoatIds));
            return StatusCode(503, ApiResponse<BoatListingComparisonAnalysis>.Fail(
                "AI comparison analysis is temporarily unavailable. Please try again shortly.", "AI_UNAVAILABLE"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating comparison analysis for {BoatIds}", string.Join(",", request.BoatIds));
            return StatusCode(500, ApiResponse<BoatListingComparisonAnalysis>.InternalError("An error occurred while generating the comparison analysis."));
        }
    }

    [HttpPost("{id:int}/authenticity-check")]
    [Authorize(Roles = RoleNames.ProAdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ListingAuthenticityScore>>> CheckListingAuthenticity(int id, CancellationToken ct = default)
    {
        try
        {
            var authenticityScore = await _boatListingAI.CheckListingAuthenticityAsync(id, ct);

            _logger.LogInformation("Authenticity check completed for boat {BoatId} - Score: {Score}, Risk: {Risk}",
                id, authenticityScore.AuthenticityScore, authenticityScore.RiskLevel);

            return Ok(ApiResponse<ListingAuthenticityScore>.Ok(authenticityScore, "Authenticity check completed"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ListingAuthenticityScore>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking authenticity for boat ID: {BoatId}", id);
            return StatusCode(500, ApiResponse<ListingAuthenticityScore>.InternalError("An error occurred while checking listing authenticity."));
        }
    }
}
