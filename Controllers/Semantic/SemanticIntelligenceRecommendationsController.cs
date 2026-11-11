using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services;
using SailNexus.Services.Semantic;

namespace SailNexus.Controllers.Semantic;

/// <summary>
/// Per-user recommendations + interactions + rejections surface. URLs
/// preserved byte-for-byte under <c>/api/semanticintelligence</c>.
///
/// SignalR fan-out is delegated to <see cref="ISemanticBroadcaster"/> —
/// the controller never holds an <c>IHubContext</c>. The broadcaster is
/// the one place where hub plumbing lives, whether the source is the
/// `scraper:semantic` stream consumer or an HTTP-driven user action.
/// </summary>
[ApiController]
[Route("api/semanticintelligence")]
[Authorize]
public class SemanticIntelligenceRecommendationsController : ApiControllerBase
{
    private readonly ISemanticAnalysisOrchestrator _orchestrator;
    private readonly ISemanticRecommendationsManager _recommendations;
    private readonly ISemanticInsightsManager _insights;
    private readonly IRecommendationPersistenceService _recommendationPersistence;
    private readonly ISemanticBroadcaster _broadcaster;
    private readonly ILogger<SemanticIntelligenceRecommendationsController> _logger;

    public SemanticIntelligenceRecommendationsController(
        ISemanticAnalysisOrchestrator orchestrator,
        ISemanticRecommendationsManager recommendations,
        ISemanticInsightsManager insights,
        IRecommendationPersistenceService recommendationPersistence,
        ISemanticBroadcaster broadcaster,
        ILogger<SemanticIntelligenceRecommendationsController> logger)
    {
        _orchestrator = orchestrator;
        _recommendations = recommendations;
        _insights = insights;
        _recommendationPersistence = recommendationPersistence;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("recommendations/generate")]
    public async Task<ActionResult<ApiResponse<SemanticRecommendationResultDto?>>> GenerateSemanticRecommendations(
        [FromBody] SemanticRecommendationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<SemanticRecommendationResultDto?>.Unauthorized("User not authenticated"));
            }

            _logger.LogInformation("Generating semantic recommendations for user {UserId}", userId);

            var result = await _orchestrator.GenerateSemanticRecommendationsAsync(
                request.ScraperRunId,
                request.ScraperId,
                request.UserPreferences,
                request.RecommendationType,
                request.Context,
                request.MaxRecommendations,
                cancellationToken
            );

            if (result != null)
            {
                await _broadcaster.BroadcastUserRecommendationUpdateAsync(userId, result, cancellationToken);
                try
                {
                    await _broadcaster.BroadcastUserRecommendationsRefreshAsync(
                        userId,
                        result.RecommendationItems?.Count ?? 0,
                        "New semantic recommendations generated!",
                        cancellationToken);
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send RecommendationHub notification for user {UserId}", userId);
                }
            }

            return Ok(ApiResponse<SemanticRecommendationResultDto?>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating semantic recommendations");
            return StatusCode(500, ApiResponse<SemanticRecommendationResultDto?>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get personalized recommendations for current user.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("recommendations/personalized")]
    public async Task<ActionResult<ApiResponse<PagedResult<SemanticRecommendationItemDto>>>> GetPersonalizedRecommendations(
        [FromQuery] int maxRecommendations = 10,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<PagedResult<SemanticRecommendationItemDto>>.Unauthorized("User not authenticated"));
            }

            maxRecommendations = Math.Clamp(maxRecommendations, 1, 200);
            // Use default preferences (user can customize via POST endpoint)
            var preferences = new RecommendationPreferencesDto();
            var result = await _recommendations.GetPersonalizedRecommendationsAsync(
                userId, preferences, maxRecommendations, cancellationToken);

            return Ok(ApiResponse<PagedResult<SemanticRecommendationItemDto>>.Ok(result.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting personalized recommendations");
            return StatusCode(500, ApiResponse<PagedResult<SemanticRecommendationItemDto>>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get personalized recommendations (POST version with preferences in body).
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("recommendations/personalized")]
    public async Task<ActionResult<ApiResponse<PagedResult<SemanticRecommendationItemDto>>>> GetPersonalizedRecommendationsPost(
        [FromBody] PersonalizedRecommendationsRequest request,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(ApiResponse<PagedResult<SemanticRecommendationItemDto>>.Unauthorized("User not authenticated"));

            _logger.LogInformation("Getting personalized recommendations (POST) for user {UserId}", userId);

            var result = await _recommendations.GetPersonalizedRecommendationsAsync(
                userId, request.Preferences, request.MaxRecommendations, cancellationToken);

            if (result != null && result.Any())
            {
                try
                {
                    await _broadcaster.BroadcastUserRecommendationsRefreshAsync(
                        userId,
                        result.Count,
                        $"Found {result.Count} personalized recommendations!",
                        cancellationToken);
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send RecommendationHub notification for user {UserId}", userId);
                }
            }

            return Ok(ApiResponse<PagedResult<SemanticRecommendationItemDto>>.Ok((result ?? new List<SemanticRecommendationItemDto>()).ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting personalized recommendations (POST)");
            return StatusCode(500, ApiResponse<PagedResult<SemanticRecommendationItemDto>>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Track recommendation interaction.
    /// PRO+ SUBSCRIPTION REQUIRED (tracking is part of AI features).
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpPost("recommendations/track-interaction")]
    public async Task<ActionResult<ApiResponse<bool>>> TrackRecommendationInteraction(
        [FromBody] RecommendationInteractionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _recommendations.TrackRecommendationInteractionAsync(
                request.RecommendationItemId,
                request.InteractionType,
                request.Metadata,
                cancellationToken
            );

            if (result)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    try
                    {
                        await _broadcaster.BroadcastUserInteractionTrackedAsync(userId, new
                        {
                            recommendationItemId = request.RecommendationItemId,
                            interactionType = request.InteractionType,
                            timestamp = DateTime.UtcNow
                        }, cancellationToken);
                    }
                    catch (Exception hubEx)
                    {
                        _logger.LogWarning(hubEx, "Failed to send RecommendationHub interaction notification for user {UserId}", userId);
                    }
                }
            }

            return Ok(ApiResponse<bool>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking recommendation interaction");
            return StatusCode(500, ApiResponse<bool>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get user recommendation statistics.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("recommendations/user-stats")]
    public async Task<ActionResult<ApiResponse<RecommendationStatisticsDto>>> GetUserRecommendationStats(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<RecommendationStatisticsDto>.Unauthorized("User not authenticated"));
            }

            var result = await _recommendations.GetUserRecommendationStatsAsync(userId, fromDate, toDate, cancellationToken);
            return Ok(ApiResponse<RecommendationStatisticsDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user recommendation stats");
            return StatusCode(500, ApiResponse<RecommendationStatisticsDto>.InternalError("An internal error occurred."));
        }
    }

    /// <summary>
    /// Get global recommendation statistics (all users).
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    [HttpGet("recommendations/statistics")]
    public async Task<ActionResult<ApiResponse<RecommendationStatisticsDto>>> GetRecommendationStatistics(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting global recommendation statistics");

            var result = await _insights.GetRecommendationStatisticsAsync(fromDate, toDate, cancellationToken);

            return Ok(ApiResponse<RecommendationStatisticsDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendation statistics");
            return StatusCode(500, ApiResponse<RecommendationStatisticsDto>.InternalError("An internal error occurred."));
        }
    }

    [HttpGet("interactions/sync")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<InteractionSyncResponse>> GetInteractionsForSync(
        [FromQuery] DateTime? since = null,
        [FromQuery] int limit = 10000,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var sinceDate = since ?? DateTime.UtcNow.AddDays(-7);
            var interactions = await _recommendationPersistence.GetRecentInteractionsAsync(sinceDate, limit, cancellationToken);

            return Ok(new InteractionSyncResponse
            {
                Success = true,
                Interactions = interactions,
                TotalCount = interactions.Count,
                SyncedAt = DateTime.UtcNow,
                Since = sinceDate
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting interactions for sync");
            return StatusCode(500, new InteractionSyncResponse
            {
                Success = false,
                Error = "An internal error occurred."
            });
        }
    }

    [HttpGet("rejections/user/{userId}")]
    public async Task<ActionResult<ApiResponse<UserRejectionsResponse>>> GetUserRejections(
        string userId,
        [FromQuery] DateTime? since = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // If requesting own rejections, use current user
            var requestingUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var targetUserId = userId == "me" ? requestingUserId : userId;

            if (string.IsNullOrEmpty(targetUserId))
            {
                return Unauthorized(ApiResponse<UserRejectionsResponse>.Unauthorized("User not authenticated"));
            }

            var rejections = await _recommendationPersistence.GetUserRejectionsAsync(targetUserId, since, cancellationToken);
            var rejectedBoatIds = await _recommendationPersistence.GetUserRejectedBoatIdsAsync(targetUserId, null, cancellationToken);

            return Ok(ApiResponse<UserRejectionsResponse>.Ok(new UserRejectionsResponse
            {
                Success = true,
                UserId = targetUserId,
                Rejections = rejections,
                RejectedBoatIds = rejectedBoatIds,
                TotalCount = rejections.Count
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting rejections for user {UserId}", userId);
            return StatusCode(500, ApiResponse<UserRejectionsResponse>.InternalError("An internal error occurred."));
        }
    }

    [HttpPost("rejections")]
    public async Task<ActionResult<ApiResponse<RejectionRecordResponse>>> RecordRejection(
        [FromBody] RecordRejectionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<RejectionRecordResponse>.Unauthorized("User not authenticated"));
            }

            var success = await _recommendationPersistence.RecordRejectionAsync(
                userId,
                request.BoatListingId,
                request.RecommendationItemId,
                request.Reason,
                request.RejectionCategory,
                request.Source,
                cancellationToken);

            if (success)
            {
                await _broadcaster.BroadcastRejectionRecordedAsync(userId, request.BoatListingId, request.RejectionCategory, cancellationToken);
                try
                {
                    await _broadcaster.BroadcastUserRecommendationsUpdatedAsync(userId, new
                    {
                        boatListingId = request.BoatListingId,
                        action = "rejected",
                        rejectionCategory = request.RejectionCategory,
                        timestamp = DateTime.UtcNow
                    }, cancellationToken);
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send RecommendationHub rejection notification for user {UserId}", userId);
                }
            }

            return Ok(ApiResponse<RejectionRecordResponse>.Ok(new RejectionRecordResponse
            {
                Success = success,
                Message = success ? "Rejection recorded successfully" : "Failed to record rejection"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording rejection");
            return StatusCode(500, ApiResponse<RejectionRecordResponse>.InternalError(
                "An internal error occurred while recording the rejection."));
        }
    }

    [HttpPost("interactions")]
    public async Task<ActionResult<ApiResponse<InteractionRecordResponse>>> RecordInteraction(
        [FromBody] RecordInteractionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<InteractionRecordResponse>.Unauthorized("User not authenticated"));
            }

            var success = await _recommendationPersistence.RecordInteractionAsync(
                userId,
                request.BoatListingId,
                request.InteractionType,
                request.InteractionScore,
                request.RecommendationItemId,
                request.Source,
                request.SessionId,
                cancellationToken);

            // If it's a dislike/negative interaction, also record as rejection
            if (success && IsNegativeInteraction(request.InteractionType))
            {
                await _recommendationPersistence.RecordRejectionAsync(
                    userId,
                    request.BoatListingId,
                    request.RecommendationItemId,
                    null,
                    "dislike",
                    request.Source,
                    cancellationToken);
            }

            if (success)
            {
                try
                {
                    await _broadcaster.BroadcastUserInteractionTrackedAsync(userId, new
                    {
                        boatListingId = request.BoatListingId,
                        interactionType = request.InteractionType,
                        recommendationItemId = request.RecommendationItemId,
                        timestamp = DateTime.UtcNow
                    }, cancellationToken);
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to send RecommendationHub interaction notification for user {UserId}", userId);
                }
            }

            return Ok(ApiResponse<InteractionRecordResponse>.Ok(new InteractionRecordResponse
            {
                Success = success,
                Message = success ? "Interaction recorded successfully" : "Failed to record interaction"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recording interaction");
            return StatusCode(500, ApiResponse<InteractionRecordResponse>.InternalError(
                "An internal error occurred while recording the interaction."));
        }
    }

    [HttpGet("interactions/user")]
    public async Task<ActionResult<ApiResponse<UserInteractionsResponse>>> GetUserInteractions(
        [FromQuery] DateTime? since = null,
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<UserInteractionsResponse>.Unauthorized("User not authenticated"));
            }

            var interactions = await _recommendationPersistence.GetUserInteractionsAsync(userId, since, limit, cancellationToken);

            return Ok(ApiResponse<UserInteractionsResponse>.Ok(new UserInteractionsResponse
            {
                Success = true,
                UserId = userId,
                Interactions = interactions,
                TotalCount = interactions.Count
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user interactions");
            return StatusCode(500, ApiResponse<UserInteractionsResponse>.InternalError("An internal error occurred."));
        }
    }

    private static bool IsNegativeInteraction(string interactionType)
    {
        return interactionType.ToLower() switch
        {
            "dislike" => true,
            "negative_feedback" => true,
            "recommendation_negative_feedback" => true,
            "not_interested" => true,
            "hide" => true,
            _ => false
        };
    }
}
