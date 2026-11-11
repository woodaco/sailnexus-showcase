using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticRecommendationsManager : ISemanticRecommendationsManager
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SemanticRecommendationsManager> _logger;

    public SemanticRecommendationsManager(
        IPythonScraperHttpClient pythonClient,
        IServiceProvider serviceProvider,
        ILogger<SemanticRecommendationsManager> logger)
    {
        _pythonClient = pythonClient;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<List<SemanticRecommendationItemDto>> GetPersonalizedRecommendationsAsync(string userId, RecommendationPreferencesDto preferences, int maxRecommendations = 10, CancellationToken cancellationToken = default)
    {
        // Skip semantic operations when only placeholder seed data exists
        // (extraction pipeline hasn't completed yet — avoid competing for LLM)
        try
        {
            using var checkScope = _serviceProvider.CreateScope();
            var checkContext = checkScope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var hasRealData = await checkContext.BoatListings
                .AnyAsync(b => b.Source != null, cancellationToken);
            if (!hasRealData)
            {
                _logger.LogDebug("Skipping personalized recommendations — no listings present");
                return new List<SemanticRecommendationItemDto>();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not check for placeholder data — proceeding with recommendations");
        }

        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                user_id = userId,
                preferences,
                max_recommendations = maxRecommendations
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/personalized-recommendations"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var recommendationsResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (recommendationsResponse != null && recommendationsResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    var recommendations = new List<SemanticRecommendationItemDto>();

                    if (dataElement.TryGetProperty("recommendations", out var recsElement))
                    {
                        foreach (var recElement in recsElement.EnumerateArray())
                        {
                            recommendations.Add(new SemanticRecommendationItemDto
                            {
                                ItemId = SemanticJsonHelpers.ExtractStringField(recElement, "item_id") ?? Guid.NewGuid().ToString(),
                                SimilarityScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(recElement, "similarity_score") ?? 0.0f),
                                RelevanceScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(recElement, "relevance_score") ?? 0.0f),
                                InvestmentScore = (decimal?)SemanticJsonHelpers.ExtractFloatField(recElement, "investment_score"),
                                RankingPosition = SemanticJsonHelpers.ExtractIntField(recElement, "ranking_position") ?? recommendations.Count + 1,
                                IsViewed = false,
                                IsClicked = false,
                                IsLiked = false,
                                CreatedAt = DateTime.UtcNow,
                                BoatData = new RecommendationBoatDataDto
                                {
                                    Title = SemanticJsonHelpers.ExtractStringField(recElement, "title") ?? "Recommendation",
                                    Description = SemanticJsonHelpers.ExtractStringField(recElement, "description") ?? ""
                                },
                                RecommendationReasons = new List<RecommendationReasonDto>
                                {
                                    new RecommendationReasonDto
                                    {
                                        ReasonType = SemanticJsonHelpers.ExtractStringField(recElement, "recommendation_type") ?? "General",
                                        Reason = SemanticJsonHelpers.ExtractStringField(recElement, "reason") ?? "System recommendation",
                                        Weight = (decimal)(SemanticJsonHelpers.ExtractFloatField(recElement, "confidence") ?? 0.5f),
                                        Explanation = SemanticJsonHelpers.ExtractStringField(recElement, "estimated_impact") ?? "Unknown impact"
                                    }
                                }
                            });
                        }
                    }

                    return recommendations;
                }
            }

            return new List<SemanticRecommendationItemDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting personalized recommendations for user {UserId}", userId);
            return new List<SemanticRecommendationItemDto>();
        }
    }

    public async Task<bool> TrackRecommendationInteractionAsync(int recommendationItemId, string interactionType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var isNegativeFeedback = interactionType.ToLowerInvariant() switch
            {
                "dislike" or "negative_feedback" or "not_interested" => true,
                _ => false
            };

            if (isNegativeFeedback)
            {
                await UpdateRecommendationItemForNegativeFeedbackAsync(
                    recommendationItemId,
                    interactionType,
                    metadata?.GetValueOrDefault("reason") as string,
                    metadata?.GetValueOrDefault("category") as string,
                    cancellationToken);
            }

            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                recommendation_item_id = recommendationItemId,
                interaction_type = interactionType,
                metadata = metadata ?? new Dictionary<string, object>(),
                timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/track-interaction"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Successfully tracked interaction {InteractionType} for recommendation {RecommendationId}",
                    interactionType, recommendationItemId);
                return true;
            }
            else
            {
                _logger.LogWarning("Failed to track interaction to Python: {StatusCode}", response.StatusCode);
                return isNegativeFeedback;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking recommendation interaction");
            return false;
        }
    }

    public async Task<RecommendationStatisticsDto> GetUserRecommendationStatsAsync(string userId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var queryParams = new List<string> { $"user_id={userId}" };
            if (fromDate.HasValue)
                queryParams.Add($"from_date={fromDate.Value:yyyy-MM-ddTHH:mm:ssZ}");
            if (toDate.HasValue)
                queryParams.Add($"to_date={toDate.Value:yyyy-MM-ddTHH:mm:ssZ}");

            var queryString = "?" + string.Join("&", queryParams);
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/user-recommendation-stats{queryString}"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var statsResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (statsResponse != null && statsResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return new RecommendationStatisticsDto
                    {
                        TotalRecommendations = SemanticJsonHelpers.ExtractIntField(dataElement, "total_recommendations") ?? 0,
                        ViewedRecommendations = SemanticJsonHelpers.ExtractIntField(dataElement, "viewed_recommendations") ?? 0,
                        ClickedRecommendations = SemanticJsonHelpers.ExtractIntField(dataElement, "clicked_recommendations") ?? 0,
                        LikedRecommendations = SemanticJsonHelpers.ExtractIntField(dataElement, "liked_recommendations") ?? 0,
                        ClickThroughRate = (decimal)(SemanticJsonHelpers.ExtractFloatField(dataElement, "click_through_rate") ?? 0.0f),
                        LikeRate = (decimal)(SemanticJsonHelpers.ExtractFloatField(dataElement, "like_rate") ?? 0.0f),
                        AverageRelevanceScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(dataElement, "average_relevance_score") ?? 0.0f),
                        AverageUserFeedbackScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(dataElement, "average_user_feedback_score") ?? 0.0f),
                        RecommendationTypeBreakdown = new RecommendationTypeBreakdownDto(),
                        TopPerformingRecommendations = new List<TopPerformingRecommendationDto>()
                    };
                }
            }

            return new RecommendationStatisticsDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user recommendation stats for {UserId}", userId);
            return new RecommendationStatisticsDto();
        }
    }

    private async Task UpdateRecommendationItemForNegativeFeedbackAsync(
        int recommendationItemId,
        string interactionType,
        string? reason,
        string? category,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var persistenceService = scope.ServiceProvider.GetRequiredService<IRecommendationPersistenceService>();

            var item = await dbContext.SemanticRecommendationItems
                .Include(i => i.SemanticRecommendationResult)
                    .ThenInclude(r => r!.User)
                .FirstOrDefaultAsync(i => i.Id == recommendationItemId, cancellationToken);

            if (item == null)
            {
                _logger.LogWarning(
                    "Recommendation item {ItemId} not found for negative feedback update",
                    recommendationItemId);
                return;
            }

            item.UserFeedbackScore = -1m;
            item.EffectivenessScore = Math.Max(0m, item.EffectivenessScore - 0.3m);
            item.LastInteractionAt = DateTime.UtcNow;
            item.InteractionCount++;
            item.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Updated recommendation item {ItemId}: UserFeedbackScore=-1, EffectivenessScore={Effectiveness}",
                recommendationItemId, item.EffectivenessScore);

            var aspNetUserId = item.SemanticRecommendationResult?.User?.AspNetUserId;
            var boatListingId = item.BoatListingId;

            if (!string.IsNullOrEmpty(aspNetUserId) && boatListingId.HasValue)
            {
                await persistenceService.RecordRejectionAsync(
                    aspNetUserId,
                    boatListingId.Value,
                    recommendationItemId,
                    reason,
                    category ?? interactionType,
                    "recommendation_feedback",
                    cancellationToken);

                await persistenceService.RecordInteractionAsync(
                    aspNetUserId,
                    boatListingId.Value,
                    interactionType,
                    -0.5m,
                    recommendationItemId,
                    "recommendation_feedback",
                    null,
                    cancellationToken);

                _logger.LogInformation(
                    "Recorded rejection for user {UserId}, boat {BoatId}, reason: {Reason}",
                    aspNetUserId, boatListingId, reason ?? category ?? "not specified");
            }
            else
            {
                _logger.LogWarning(
                    "Could not record rejection - missing user ({UserId}) or boat ({BoatId}) info",
                    aspNetUserId ?? "null", boatListingId?.ToString() ?? "null");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error updating recommendation item {ItemId} for negative feedback",
                recommendationItemId);
        }
    }
}
