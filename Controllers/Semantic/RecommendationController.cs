using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Recommendations;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Boats;
using SailNexus.Services.Semantic;
using System.Security.Claims;

namespace SailNexus.Controllers.Semantic;

/// <summary>
/// AI-powered recommendation controller.
/// PRO+ SUBSCRIPTION REQUIRED for all endpoints.
/// </summary>
[ApiController]
[Route("api/recommendations")]
[Authorize]
public class RecommendationController : ApiControllerBase
{
    // T-0688: RecommendationManager god-class split into 6 narrow managers.
    // This controller hits every public endpoint so it composes all 6.
    private readonly IPersonalizedRecommendationManager _personalized;
    private readonly IBoatSimilarityManager _similarity;
    private readonly IDealQualityAnalyzer _dealQuality;
    private readonly IInvestmentAnalyzer _investment;
    private readonly IMarketTrendsManager _marketTrends;
    private readonly IUserPreferencesManager _userPreferences;
    private readonly ISemanticBroadcaster _broadcaster;
    private readonly IRecommendationPersistenceService _persistenceService;
    // T-0688: split ISemanticRecommendationClient god-dep — controller takes
    // only the three narrow surfaces it actually uses across /interact +
    // /similarity + /embedding-health + /reindex.
    private readonly ISemanticUserActivityClient _semanticUserActivity;
    private readonly ISemanticSearchClient _semanticSearch;
    private readonly ISemanticServiceHealthClient _semanticHealth;
    private readonly IBoatAnalysisPersistenceService _analysisPersistence;
    private readonly IBoatRepository _boatRepository;
    private readonly IListingRepository _listingRepository;
    private readonly IUserService _userService;
    private readonly ILogger<RecommendationController> _logger;

    public RecommendationController(
        IPersonalizedRecommendationManager personalized,
        IBoatSimilarityManager similarity,
        IDealQualityAnalyzer dealQuality,
        IInvestmentAnalyzer investment,
        IMarketTrendsManager marketTrends,
        IUserPreferencesManager userPreferences,
        ISemanticBroadcaster broadcaster,
        IRecommendationPersistenceService persistenceService,
        ISemanticUserActivityClient semanticUserActivity,
        ISemanticSearchClient semanticSearch,
        ISemanticServiceHealthClient semanticHealth,
        IBoatAnalysisPersistenceService analysisPersistence,
        IBoatRepository boatRepository,
        IListingRepository listingRepository,
        IUserService userService,
        ILogger<RecommendationController> logger)
    {
        _personalized = personalized;
        _similarity = similarity;
        _dealQuality = dealQuality;
        _investment = investment;
        _marketTrends = marketTrends;
        _userPreferences = userPreferences;
        _broadcaster = broadcaster;
        _persistenceService = persistenceService;
        _semanticUserActivity = semanticUserActivity;
        _semanticSearch = semanticSearch;
        _semanticHealth = semanticHealth;
        _analysisPersistence = analysisPersistence;
        _boatRepository = boatRepository;
        _listingRepository = listingRepository;
        _userService = userService;
        _logger = logger;
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("personalized")]
    [ProducesResponseType(typeof(ApiResponse<RecommendationResult>), 200)]
    public async Task<ActionResult<ApiResponse<RecommendationResult>>> GetPersonalizedRecommendations(
        [FromQuery] PersonalizedFiltersDto filters)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();

            var locations = new List<string>();
            if (!string.IsNullOrEmpty(filters.Location)) locations.Add(filters.Location);
            if (!string.IsNullOrEmpty(filters.State)) locations.Add(filters.State);

            var request = new RecommendationRequest
            {
                Count = filters.Count,
                MinPrice = filters.MinPrice,
                MaxPrice = filters.MaxPrice,
                MinLength = filters.MinLength,
                MaxLength = filters.MaxLength,
                MinYear = filters.MinYear,
                MaxYear = filters.MaxYear,
                PreferredLocations = locations,
                PreferredMakes = filters.Makes ?? new List<string>(),
                BoatTypes = filters.BoatTypes ?? new List<string>(),
                SortBy = filters.SortBy,
                MaxDistance = filters.MaxDistance,
                MaxTravelCost = filters.MaxTravelCost,
                IncludeSeasonalDeals = filters.IncludeSeasonalDeals,
                OnlyHighRated = filters.OnlyHighRated,
            };

            var result = await _personalized.GetPersonalizedRecommendationsAsync(userId, request);
            return Ok(ApiResponse<RecommendationResult>.Ok(result));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<RecommendationResult>.Unauthorized());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting personalized recommendations");
            return StatusCode(500, ApiResponse<RecommendationResult>.InternalError("Failed to get recommendations"));
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("similar/{boatId:int}")]
    public async Task<ActionResult<ApiResponse<PagedResult<SimilarBoat>>>> GetSimilarBoats(
        int boatId,
        [FromQuery] int count = 10,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            count = Math.Clamp(count, 1, 100);
            var result = await _similarity.FindSimilarBoatsAsync(boatId, count);
            return Ok(ApiResponse<PagedResult<SimilarBoat>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting similar boats for {BoatId}", boatId);
            return StatusCode(500, ApiResponse<PagedResult<SimilarBoat>>.InternalError("Failed to get similar boats"));
        }
    }

    [HttpGet("trending")]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatRecommendationDto>>>> GetTrendingBoats(
        [FromQuery] int count = 20,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            count = Math.Clamp(count, 1, 200);
            var result = await _similarity.GetTrendingBoatsAsync(count);
            return Ok(ApiResponse<PagedResult<BoatRecommendationDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting trending boats");
            return StatusCode(500, ApiResponse<PagedResult<BoatRecommendationDto>>.InternalError("Failed to get trending boats"));
        }
    }

    [HttpPost("interaction")]
    public async Task<ActionResult<ApiResponse<SuccessResponse>>> TrackUserInteraction([FromBody] UserInteractionRequest request)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var interaction = new SailNexus.Models.Analytics.UserInteraction
            {
                UserId = userId,
                BoatListingId = request.BoatId,
                InteractionType = request.InteractionType,
                Details = request.Details,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = HttpContext.Request.Headers["User-Agent"].ToString()
            };

            await _userPreferences.TrackUserInteractionAsync(aspNetUserId, interaction);

            try
            {
                await _broadcaster.BroadcastUserInteractionTrackedAsync(aspNetUserId,
                    new { boatId = request.BoatId, interactionType = request.InteractionType, timestamp = DateTime.UtcNow });
            }
            catch (Exception hubEx)
            {
                _logger.LogWarning(hubEx, "Failed to send SignalR interaction notification for user {UserId}", aspNetUserId);
            }

            return Ok(ApiResponse<SuccessResponse>.Ok(new SuccessResponse(true, null)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking user interaction");
            return StatusCode(500, ApiResponse<SuccessResponse>.InternalError("Failed to track interaction"));
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("market-trends")]
    public async Task<ActionResult<ApiResponse<MarketTrendPrediction>>> GetMarketTrends(
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] string? location = null)
    {
        try
        {
            var request = new RecommendationRequest
            {
                MinPrice = minPrice,
                MaxPrice = maxPrice,
                PreferredLocations = !string.IsNullOrEmpty(location) ? new List<string> { location } : new()
            };

            var result = await _marketTrends.PredictMarketTrendsAsync(request);
            return Ok(ApiResponse<MarketTrendPrediction>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market trends");
            return StatusCode(500, ApiResponse<MarketTrendPrediction>.InternalError("Failed to get market trends"));
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("deal-quality/{boatId:int}")]
    public async Task<ActionResult<ApiResponse<DealQualityScore>>> GetDealQuality(int boatId)
    {
        try
        {
            // Check for stored deal score first
            var storedBundle = await _analysisPersistence.GetStoredAnalysisAsync(boatId);
            if (storedBundle?.FullDealQuality != null)
            {
                _logger.LogInformation("Using stored full deal quality for boat ID {BoatId}", boatId);
                return Ok(ApiResponse<DealQualityScore>.Ok(storedBundle.FullDealQuality));
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var userPreferences = await _userPreferences.GetUserPreferencesAsync(userId);

            var result = await _dealQuality.AnalyzeDealQualityAsync(boatId, userPreferences);

            // Deal quality results from direct API calls are returned inline.
            // Persistent storage happens through the batch analysis pipeline
            // (ListingAnalysisComponentJob → SaveComponentResultAsync).

            return Ok(ApiResponse<DealQualityScore>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing deal quality for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<DealQualityScore>.InternalError("Failed to analyze deal quality"));
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("seasonal-insights")]
    public async Task<ActionResult<ApiResponse<SeasonalInsight>>> GetSeasonalInsights(
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null)
    {
        try
        {
            var request = new RecommendationRequest
            {
                MinPrice = minPrice,
                MaxPrice = maxPrice
            };

            var result = await _marketTrends.GetSeasonalInsightsAsync(request);
            return Ok(ApiResponse<SeasonalInsight>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting seasonal insights");
            return StatusCode(500, ApiResponse<SeasonalInsight>.InternalError("Failed to get seasonal insights"));
        }
    }

    /// <summary>
    /// Analyzes investment potential for a specific boat.
    /// Provides ROI projections, depreciation rates, liquidity analysis, and investment recommendations.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("investment-analysis/{boatId:int}")]
    public async Task<ActionResult<ApiResponse<InvestmentAnalysis>>> AnalyzeInvestment(
        int boatId,
        [FromBody] InvestmentCriteria? criteria = null)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();

            // Use default criteria if not provided
            var investmentCriteria = criteria ?? new InvestmentCriteria
            {
                TargetROI = 5m,
                HoldingPeriod = 5,
                InvestmentGoal = "appreciation",
                RiskTolerance = 50m,
                ConsiderCharterPotential = true
            };

            var result = await _investment.AnalyzeInvestmentPotentialAsync(boatId, investmentCriteria);

            try
            {
                await _broadcaster.BroadcastUserRecommendationScoreUpdateAsync(userId, new
                {
                    boatId,
                    newScore = result.ROIProjection,
                    reason = "Investment analysis completed",
                    investmentGrade = result.InvestmentGrade,
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception hubEx)
            {
                _logger.LogWarning(hubEx, "Failed to send SignalR investment analysis notification for boat {BoatId}", boatId);
            }

            return Ok(ApiResponse<InvestmentAnalysis>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing investment potential for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<InvestmentAnalysis>.InternalError("Failed to analyze investment potential"));
        }
    }

    /// <summary>
    /// Gets investment analysis using GET with query parameters (alternative to POST).
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("investment-analysis/{boatId:int}")]
    public async Task<ActionResult<ApiResponse<InvestmentAnalysis>>> GetInvestmentAnalysis(
        int boatId,
        [FromQuery] decimal targetROI = 5m,
        [FromQuery] int holdingPeriod = 5,
        [FromQuery] string investmentGoal = "appreciation",
        [FromQuery] decimal riskTolerance = 50m,
        [FromQuery] bool considerCharterPotential = true)
    {
        try
        {
            var criteria = new InvestmentCriteria
            {
                TargetROI = targetROI,
                HoldingPeriod = holdingPeriod,
                InvestmentGoal = investmentGoal,
                RiskTolerance = riskTolerance,
                ConsiderCharterPotential = considerCharterPotential
            };

            var result = await _investment.AnalyzeInvestmentPotentialAsync(boatId, criteria);
            return Ok(ApiResponse<InvestmentAnalysis>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing investment potential for boat {BoatId}", boatId);
            return StatusCode(500, ApiResponse<InvestmentAnalysis>.InternalError("Failed to analyze investment potential"));
        }
    }

    [HttpPost("feedback/{recommendationItemId:int}")]
    public async Task<ActionResult<ApiResponse<SuccessResponse>>> SubmitFeedback(
        int recommendationItemId,
        [FromBody] RecommendationFeedbackRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();

            // Record feedback in persistence layer
            var success = await _persistenceService.RecordFeedbackAsync(
                recommendationItemId,
                request.Score,
                request.FeedbackType);

            if (!success)
            {
                return NotFound(ApiResponse<SuccessResponse>.NotFound("Recommendation item not found"));
            }

            // Send interaction to Python for learning (fire-and-forget)
            _ = Task.Run(async () =>
            {
                try
                {
                    await _semanticUserActivity.TrackUserInteractionAsync(
                        userId,
                        "recommendation_feedback",
                        new Dictionary<string, object>
                        {
                            ["recommendation_item_id"] = recommendationItemId,
                            ["score"] = request.Score,
                            ["feedback_type"] = request.FeedbackType ?? "general"
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to send feedback to Python service - non-critical");
                }
            });

            try
            {
                await _broadcaster.BroadcastUserRecommendationsUpdatedAsync(userId, new
                {
                    recommendationItemId,
                    score = request.Score,
                    feedbackType = request.FeedbackType ?? "general",
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception hubEx)
            {
                _logger.LogWarning(hubEx, "Failed to send SignalR feedback notification for user {UserId}", userId);
            }

            return Ok(ApiResponse<SuccessResponse>.Ok(new SuccessResponse(true, "Feedback recorded successfully")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting feedback for recommendation item {ItemId}", recommendationItemId);
            return StatusCode(500, ApiResponse<SuccessResponse>.InternalError("Failed to submit feedback"));
        }
    }

    [HttpGet("history")]
    public async Task<ActionResult<ApiResponse<PagedResult<Models.SemanticIntelligence.SemanticRecommendationResult>>>> GetRecommendationHistory(
        [FromQuery] int limit = 100,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 500);
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var history = await _persistenceService.GetRecommendationHistoryAsync(userId, limit);
            return Ok(ApiResponse<PagedResult<Models.SemanticIntelligence.SemanticRecommendationResult>>.Ok(history.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendation history");
            return StatusCode(500, ApiResponse<PagedResult<Models.SemanticIntelligence.SemanticRecommendationResult>>.InternalError("Failed to get recommendation history"));
        }
    }

    [HttpGet("effectiveness")]
    public async Task<ActionResult<ApiResponse<RecommendationEffectivenessMetrics>>> GetEffectivenessMetrics(
        [FromQuery] int days = 30)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var since = DateTime.UtcNow.AddDays(-days);
            var metrics = await _persistenceService.GetEffectivenessMetricsAsync(userId, since);
            return Ok(ApiResponse<RecommendationEffectivenessMetrics>.Ok(metrics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting effectiveness metrics");
            return StatusCode(500, ApiResponse<RecommendationEffectivenessMetrics>.InternalError("Failed to get effectiveness metrics"));
        }
    }

    [HttpPost("view/{recommendationItemId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAsViewed(int recommendationItemId)
    {
        try
        {
            var success = await _persistenceService.MarkAsViewedAsync(recommendationItemId);
            return success
                ? Ok(ApiResponse<object>.Ok(new { success = true }))
                : NotFound(ApiResponse<object>.NotFound("Recommendation item not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking recommendation item {ItemId} as viewed", recommendationItemId);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to mark as viewed"));
        }
    }

    [HttpPost("click/{recommendationItemId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAsClicked(int recommendationItemId)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var success = await _persistenceService.MarkAsClickedAsync(recommendationItemId);

            // Send to Python for learning
            _ = _semanticUserActivity.TrackUserInteractionAsync(userId, "recommendation_click",
                new Dictionary<string, object> { ["recommendation_item_id"] = recommendationItemId });

            if (success)
            {
                try
                {
                    await _broadcaster.BroadcastUserInteractionTrackedAsync(userId, new
                    {
                        recommendationItemId,
                        interactionType = "click",
                        timestamp = DateTime.UtcNow
                    });
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send SignalR click notification for user {UserId}", userId);
                }
            }

            return success
                ? Ok(ApiResponse<object>.Ok(new { success = true }))
                : NotFound(ApiResponse<object>.NotFound("Recommendation item not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking recommendation item {ItemId} as clicked", recommendationItemId);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to mark as clicked"));
        }
    }

    [HttpPost("like/{recommendationItemId:int}")]
    public async Task<ActionResult<ApiResponse<object>>> ToggleLike(
        int recommendationItemId,
        [FromQuery] bool isLiked = true)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
            var success = await _persistenceService.MarkAsLikedAsync(recommendationItemId, isLiked);

            if (success)
            {
                // Send to Python for learning
                _ = _semanticUserActivity.TrackUserInteractionAsync(userId, isLiked ? "recommendation_like" : "recommendation_unlike",
                    new Dictionary<string, object> { ["recommendation_item_id"] = recommendationItemId });

                try
                {
                    await _broadcaster.BroadcastUserRecommendationsUpdatedAsync(userId, new
                    {
                        recommendationItemId,
                        isLiked,
                        action = isLiked ? "liked" : "unliked",
                        timestamp = DateTime.UtcNow
                    });
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send SignalR like notification for user {UserId}", userId);
                }
            }

            return success
                ? Ok(ApiResponse<object>.Ok(new { success = true, isLiked }))
                : NotFound(ApiResponse<object>.NotFound("Recommendation item not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling like for recommendation item {ItemId}", recommendationItemId);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to toggle like"));
        }
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("semantic-similarity/{boatId1:int}/{boatId2:int}")]
    public async Task<ActionResult<ApiResponse<SemanticSimilarityResponse>>> GetSemanticSimilarity(int boatId1, int boatId2)
    {
        try
        {
            // Build query texts from actual boat data for meaningful similarity comparison
            // The comparison page identifies boats by LISTING id, which is how the embeddings are
            // keyed (qdrant points = listing_id). Resolve the listings to build meaningful query text.
            // The previous _boatRepository (boat MODEL) lookup always missed here (model id != listing
            // id) → weak "Boat {id}" query, which together with BoatId never being parsed from results
            // made every similarity score 0.
            var listing1 = await _listingRepository.GetByIdAsync(boatId1);
            var listing2 = await _listingRepository.GetByIdAsync(boatId2);

            var queryText1 = BuildListingQueryText(listing1, boatId1);
            var queryText2 = BuildListingQueryText(listing2, boatId2);

            var result = await _semanticSearch.GetSemanticSimilarityAsync(
                boatId1, boatId2, queryText1, queryText2);

            if (!result.Success)
            {
                return Ok(ApiResponse<SemanticSimilarityResponse>.ServiceUnavailable(
                    result.ErrorMessage ?? "Semantic similarity service is unavailable"));
            }

            var similarity = new SemanticSimilarityResponse
            {
                Success = true,
                BoatId1 = boatId1,
                BoatId2 = boatId2,
                SimilarityScore = result.SimilarityScore,
                Interpretation = SemanticSimilarityResponse.BuildInterpretation(result.SimilarityScore),
            };

            return Ok(ApiResponse<SemanticSimilarityResponse>.Ok(similarity));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error computing semantic similarity between {Id1} and {Id2}", boatId1, boatId2);
            return StatusCode(500, ApiResponse<SemanticSimilarityResponse>.InternalError(
                "Failed to compute semantic similarity"));
        }
    }

    private static string BuildListingQueryText(Models.Listings.BoatListing? listing, int listingId)
    {
        if (listing == null)
            return $"sailboat listing {listingId}";

        var parts = new List<string>();

        if (listing.Year.HasValue)
            parts.Add(listing.Year.Value.ToString());

        if (!string.IsNullOrWhiteSpace(listing.Make)) parts.Add(listing.Make);
        if (!string.IsNullOrWhiteSpace(listing.Model)) parts.Add(listing.Model);
        if (!string.IsNullOrWhiteSpace(listing.HullMaterial)) parts.Add(listing.HullMaterial);
        if (!string.IsNullOrWhiteSpace(listing.RigType)) parts.Add(listing.RigType);

        if (listing.LengthOverall.HasValue)
            parts.Add($"{listing.LengthOverall.Value:F0}ft");

        parts.Add("sailboat");

        return string.Join(" ", parts);
    }

    [HttpGet("embedding-health")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PythonEmbeddingHealthResponse>>> GetEmbeddingHealth()
    {
        try
        {
            var result = await _semanticHealth.GetEmbeddingHealthAsync();
            return Ok(ApiResponse<PythonEmbeddingHealthResponse>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting embedding health");
            return StatusCode(500, ApiResponse<PythonEmbeddingHealthResponse>.InternalError("Failed to get embedding health"));
        }
    }

    [HttpPost("reindex-embeddings")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<PythonReindexResponse>>> ReindexEmbeddings([FromQuery] string collectionName = "sailboat_listings")
    {
        try
        {
            var result = await _semanticHealth.ReindexEmbeddingsAsync(collectionName);
            if (!result.Success)
            {
                return StatusCode(503, ApiResponse<PythonReindexResponse>.ServiceUnavailable(
                    result.ErrorMessage ?? result.Message ?? "Reindex failed"));
            }
            return Ok(ApiResponse<PythonReindexResponse>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reindexing embeddings");
            return StatusCode(500, ApiResponse<PythonReindexResponse>.InternalError("Failed to reindex embeddings"));
        }
    }
}

public class RecommendationFeedbackRequest
{
    public decimal Score { get; set; }

    public string? FeedbackType { get; set; }
}

public class UserInteractionRequest
{
    public int BoatId { get; set; }
    public string InteractionType { get; set; } = "";
    public string? Details { get; set; }
}

public record SuccessResponse(bool Success, string? Message);
