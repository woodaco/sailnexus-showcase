using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Services.Boats;
using System.Security.Claims;

namespace SailNexus.Controllers.Boats;

/// <summary>
/// AI Analysis HTTP surface for boat listings. After the Phase-4 refactor,
/// this controller does NOT inline LLM calls — every analysis request is
/// dispatched through <see cref="IListingAnalysisOrchestrator"/> which
/// enqueues a Hangfire job on the "aianalysis" queue. The frontend listens
/// on SignalR (NotificationHub user group) for completion events.
///
/// Read endpoints (analysis-summary, comprehensive-analysis) return the
/// stored bundle when present. Write endpoints (per-component POSTs +
/// analysis/queue + analysis/regenerate) enqueue work and return a
/// <see cref="ListingAnalysisTicket"/> with the Hangfire job id.
/// </summary>
[ApiController]
[Route("api/boats")]
[Authorize]
[EnableRateLimiting("StandardPolicy")]
public class BoatAIAnalysisController : ControllerBase
{
    // T-0688 Wave G: narrowed from IBoatListingsManager god-interface.
    private readonly IBoatListingSearchManager _boatListingSearch;
    private readonly IBoatAnalysisPersistenceService _analysisPersistence;
    private readonly IListingAnalysisOrchestrator _orchestrator;
    private readonly ILogger<BoatAIAnalysisController> _logger;

    public BoatAIAnalysisController(
        IBoatListingSearchManager boatListingSearch,
        IBoatAnalysisPersistenceService analysisPersistence,
        IListingAnalysisOrchestrator orchestrator,
        ILogger<BoatAIAnalysisController> logger)
    {
        _boatListingSearch = boatListingSearch ?? throw new ArgumentNullException(nameof(boatListingSearch));
        _analysisPersistence = analysisPersistence ?? throw new ArgumentNullException(nameof(analysisPersistence));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private string? AspNetUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // ──────────────────────────────────────────────────────────────────────
    // Per-component endpoints — return stored Full* if present, else 202+ticket
    // ──────────────────────────────────────────────────────────────────────

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/condition-analysis")]
    [ProducesResponseType(typeof(ApiResponse<BoatConditionAnalysis>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    [ProducesResponseType(typeof(ApiResponse<BoatConditionAnalysis>), 500)]
    public async Task<IActionResult> AnalyzeCondition(int id, [FromBody] ConditionAnalysisRequest? _)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);
            if (stored?.FullConditionAnalysis != null)
            {
                return Ok(new ApiResponse<BoatConditionAnalysis>
                {
                    Success = true,
                    Data = stored.FullConditionAnalysis,
                    Message = "Condition analysis retrieved from storage"
                });
            }

            var ticket = await _orchestrator.RequestComponentAsync(
                id, AnalysisComponent.Condition, AnalysisReason.UserRequest, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Condition analysis enqueued — listen on SignalR for completion"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error queueing condition analysis for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<BoatConditionAnalysis>
            {
                Success = false,
                Message = "Failed to queue condition analysis",
                Error = new ApiError { Code = "CONDITION_ANALYSIS_ERROR", Message = ex.Message }
            });
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/market-prediction")]
    [ProducesResponseType(typeof(ApiResponse<DealAnalysisResult>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    public async Task<IActionResult> GetMarketPrediction(int id)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);
            if (stored?.FullDealAnalysis != null)
            {
                return Ok(new ApiResponse<DealAnalysisResult>
                {
                    Success = true,
                    Data = stored.FullDealAnalysis,
                    Message = "Market analysis retrieved from storage"
                });
            }

            var ticket = await _orchestrator.RequestComponentAsync(
                id, AnalysisComponent.Market, AnalysisReason.UserRequest, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Market analysis enqueued — listen on SignalR for completion"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error queueing market analysis for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<DealAnalysisResult>
            {
                Success = false,
                Message = "Failed to queue market analysis",
                Error = new ApiError { Code = "MARKET_ANALYSIS_ERROR", Message = ex.Message }
            });
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/negotiation-strategy")]
    [ProducesResponseType(typeof(ApiResponse<NegotiationStrategy>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    public async Task<IActionResult> GenerateNegotiationStrategy(int id, [FromBody] NegotiationStrategyRequest? _)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);
            if (stored?.FullNegotiationStrategy != null)
            {
                return Ok(new ApiResponse<NegotiationStrategy>
                {
                    Success = true,
                    Data = stored.FullNegotiationStrategy,
                    Message = "Negotiation strategy retrieved from storage"
                });
            }

            var ticket = await _orchestrator.RequestComponentAsync(
                id, AnalysisComponent.Negotiation, AnalysisReason.UserRequest, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Negotiation strategy enqueued — listen on SignalR for completion"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error queueing negotiation strategy for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<NegotiationStrategy>
            {
                Success = false,
                Message = "Failed to queue negotiation strategy",
                Error = new ApiError { Code = "NEGOTIATION_STRATEGY_ERROR", Message = ex.Message }
            });
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/authenticity-check")]
    [ProducesResponseType(typeof(ApiResponse<ListingAuthenticityScore>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    public async Task<IActionResult> CheckAuthenticity(int id)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);
            if (stored?.FullAuthenticityCheck != null)
            {
                return Ok(new ApiResponse<ListingAuthenticityScore>
                {
                    Success = true,
                    Data = stored.FullAuthenticityCheck,
                    Message = "Authenticity check retrieved from storage"
                });
            }

            var ticket = await _orchestrator.RequestComponentAsync(
                id, AnalysisComponent.Authenticity, AnalysisReason.UserRequest, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Authenticity check enqueued — listen on SignalR for completion"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error queueing authenticity check for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<ListingAuthenticityScore>
            {
                Success = false,
                Message = "Failed to queue authenticity check",
                Error = new ApiError { Code = "AUTHENTICITY_CHECK_ERROR", Message = ex.Message }
            });
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    // Comprehensive analysis — return all 4 stored if complete, else 202+ticket
    // ──────────────────────────────────────────────────────────────────────

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("{id}/comprehensive-analysis")]
    [ProducesResponseType(typeof(ApiResponse<BoatAnalysis>), 200)]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    [ProducesResponseType(typeof(ApiResponse<BoatAnalysis>), 500)]
    public async Task<IActionResult> GetComprehensiveAnalysis(int id)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);

            var allComponentsPresent = stored != null
                && stored.FullConditionAnalysis != null
                && stored.FullDealAnalysis != null
                && stored.FullNegotiationStrategy != null
                && stored.FullAuthenticityCheck != null;

            if (allComponentsPresent && stored != null)
            {
                var similarBoats = await _boatListingSearch.GetSimilarBoatsAsync(id);
                var bundle = new BoatAnalysis
                {
                    BoatId = id,
                    ConditionAnalysis = stored.FullConditionAnalysis,
                    DealAnalysis = stored.FullDealAnalysis,
                    NegotiationStrategy = stored.FullNegotiationStrategy,
                    AuthenticityScore = stored.FullAuthenticityCheck,
                    ComparableBoatsCount = similarBoats?.Count ?? 0,
                    OverallScore = (int)stored.OverallScore,
                    Recommendation = stored.TextSummary,
                    AnalysisDate = stored.GeneratedAt
                };
                return Ok(new ApiResponse<BoatAnalysis>
                {
                    Success = true,
                    Data = bundle,
                    Message = "Comprehensive analysis retrieved from storage"
                });
            }

            var ticket = await _orchestrator.RequestAnalysisAsync(
                id, AnalysisReason.UserRequest, AspNetUserId);

            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Comprehensive analysis enqueued — listen on SignalR for completion"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting comprehensive analysis for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<BoatAnalysis>
            {
                Success = false,
                Message = "Failed to get comprehensive analysis",
                Error = new ApiError { Code = "COMPREHENSIVE_ANALYSIS_ERROR", Message = ex.Message }
            });
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    // Orchestrator-direct endpoints — used by the frontend store
    // ──────────────────────────────────────────────────────────────────────

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/analysis/queue")]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    public async Task<IActionResult> QueueAnalysis(int id)
    {
        try
        {
            var ticket = await _orchestrator.RequestAnalysisAsync(
                id, AnalysisReason.UserRequest, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = ticket.Status == AnalysisStatus.Queued
                    ? "Analysis enqueued"
                    : $"Analysis already {ticket.Status}"
            });
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new ApiResponse<ListingAnalysisTicket>
            {
                Success = false,
                Message = ex.Message,
                Error = new ApiError { Code = "BOAT_NOT_FOUND", Message = ex.Message }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enqueuing analysis for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<ListingAnalysisTicket>
            {
                Success = false,
                Message = "Failed to enqueue analysis",
                Error = new ApiError { Code = "ENQUEUE_ERROR", Message = ex.Message }
            });
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("{id}/analysis/regenerate")]
    [ProducesResponseType(typeof(ApiResponse<ListingAnalysisTicket>), 202)]
    public async Task<IActionResult> RegenerateAnalysis(int id)
    {
        try
        {
            var ticket = await _orchestrator.RegenerateAsync(id, AspNetUserId);
            return Accepted(new ApiResponse<ListingAnalysisTicket>
            {
                Success = true,
                Data = ticket,
                Message = "Analysis invalidated and re-enqueued"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error regenerating analysis for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<ListingAnalysisTicket>
            {
                Success = false,
                Message = "Failed to regenerate analysis",
                Error = new ApiError { Code = "REGENERATE_ERROR", Message = ex.Message }
            });
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    // Read-only summary — never triggers work, only reads stored Full* fields
    // ──────────────────────────────────────────────────────────────────────

    [HttpGet("{id}/analysis-summary")]
    [ProducesResponseType(typeof(ApiResponse<AnalysisSummaryResponse>), 200)]
    public async Task<IActionResult> GetAnalysisSummary(int id)
    {
        try
        {
            var stored = await _analysisPersistence.GetStoredAnalysisAsync(id);
            if (stored == null)
            {
                return Ok(new ApiResponse<AnalysisSummaryResponse>
                {
                    Success = true,
                    Data = new AnalysisSummaryResponse { BoatId = id, HasStoredAnalysis = false },
                    Message = "No stored analysis available"
                });
            }

            var conditionScore = stored.FullConditionAnalysis?.ConditionScore;
            var authenticityScore = stored.FullAuthenticityCheck?.AuthenticityScore;
            var overallCondition = stored.FullConditionAnalysis?.OverallCondition;
            var riskLevel = stored.FullAuthenticityCheck?.RiskLevel;

            var summary = new AnalysisSummaryResponse
            {
                BoatId = id,
                HasStoredAnalysis = true,
                OverallScore = stored.OverallScore,
                TextSummary = stored.TextSummary,
                KeyInsights = stored.KeyInsights ?? new List<string>(),
                RedFlags = stored.RedFlags ?? new List<string>(),
                ConditionScore = conditionScore,
                AuthenticityScore = authenticityScore,
                OverallCondition = overallCondition,
                RiskLevel = riskLevel,
                AnalysisDate = stored.GeneratedAt,
                HasCondition = stored.FullConditionAnalysis != null,
                HasMarket = stored.FullDealAnalysis != null,
                HasNegotiation = stored.FullNegotiationStrategy != null,
                HasAuthenticity = stored.FullAuthenticityCheck != null
            };

            return Ok(new ApiResponse<AnalysisSummaryResponse>
            {
                Success = true,
                Data = summary,
                Message = "Analysis summary retrieved"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting analysis summary for boat {BoatId}", id);
            return StatusCode(500, new ApiResponse<AnalysisSummaryResponse>
            {
                Success = false,
                Message = "Failed to get analysis summary",
                Error = new ApiError { Code = "ANALYSIS_SUMMARY_ERROR", Message = ex.Message }
            });
        }
    }

    // ──────────────────────────────────────────────────────────────────────
    // Natural language search — unrelated to the AI analysis pipeline,
    // kept here because the frontend already routes to this controller.
    // ──────────────────────────────────────────────────────────────────────

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("natural-language-search")]
    [ProducesResponseType(typeof(ApiResponse<NaturalLanguageSearchResult>), 200)]
    [ProducesResponseType(typeof(ApiResponse<NaturalLanguageSearchResult>), 400)]
    [ProducesResponseType(typeof(ApiResponse<NaturalLanguageSearchResult>), 500)]
    public async Task<IActionResult> NaturalLanguageSearch(
        [FromBody] NaturalLanguageSearchRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request?.Query))
            {
                return BadRequest(new ApiResponse<NaturalLanguageSearchResult>
                {
                    Success = false,
                    Message = "Search query is required",
                    Error = new ApiError { Code = "INVALID_REQUEST", Message = "Query cannot be empty" }
                });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
            _logger.LogInformation("Processing natural language search: '{Query}' for user {UserId}",
                request.Query, userId);

            var result = await _boatListingSearch.ProcessNaturalLanguageSearchAsync(request.Query, userId);

            return Ok(new ApiResponse<NaturalLanguageSearchResult>
            {
                Success = true,
                Data = result,
                Message = "Search completed successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing natural language search");
            return StatusCode(500, new ApiResponse<NaturalLanguageSearchResult>
            {
                Success = false,
                Message = "Failed to process natural language search",
                Error = new ApiError { Code = "NL_SEARCH_ERROR", Message = ex.Message }
            });
        }
    }
}

// Response DTOs for this controller
// (request DTOs live in DTOs/Boats/AIAnalysisRequests.cs)

public class BoatAnalysis
{
    public int BoatId { get; set; }
    public BoatConditionAnalysis? ConditionAnalysis { get; set; }
    public DealAnalysisResult? DealAnalysis { get; set; }
    public NegotiationStrategy? NegotiationStrategy { get; set; }
    public ListingAuthenticityScore? AuthenticityScore { get; set; }
    public int ComparableBoatsCount { get; set; }
    public int OverallScore { get; set; }
    public string Recommendation { get; set; } = "";
    public DateTime AnalysisDate { get; set; }
}

public class AnalysisSummaryResponse
{
    public int BoatId { get; set; }
    public bool HasStoredAnalysis { get; set; }
    public decimal? OverallScore { get; set; }
    public string? TextSummary { get; set; }
    public List<string> KeyInsights { get; set; } = new();
    public List<string> RedFlags { get; set; } = new();
    public int? ConditionScore { get; set; }
    public int? AuthenticityScore { get; set; }
    public string? OverallCondition { get; set; }
    public string? RiskLevel { get; set; }
    public DateTime? AnalysisDate { get; set; }
    public bool HasCondition { get; set; }
    public bool HasMarket { get; set; }
    public bool HasNegotiation { get; set; }
    public bool HasAuthenticity { get; set; }
}
