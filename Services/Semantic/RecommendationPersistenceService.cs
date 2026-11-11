using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.SemanticIntelligence;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace SailNexus.Services;
public class RecommendationPersistenceService : IRecommendationPersistenceService
{
    private readonly SailboatNexusContext _context;
    private readonly IUserService _userService;
    private readonly ILogger<RecommendationPersistenceService> _logger;

    public RecommendationPersistenceService(
        SailboatNexusContext context,
        IUserService userService,
        ILogger<RecommendationPersistenceService> logger)
    {
        _context = context;
        _userService = userService;
        _logger = logger;
    }

    public async Task<int> SaveRecommendationResultAsync(
        string aspNetUserId,
        RecommendationResult result,
        string recommendationType = "personalized",
        string context = "buyer",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var dbResult = new SemanticRecommendationResult
            {
                UserId = userId,
                AnalysisId = Guid.NewGuid().ToString("N"),
                RecommendationType = ParseRecommendationType(recommendationType),
                RecommendationContext = context,
                ConfidenceScore = result.PersonalizationScore?.Score ?? 0m,
                TotalRecommendations = result.Recommendations.Count,
                Explanation = "Personalized recommendation based on user preferences",
                ProcessingTimeMs = 0, // Not tracked in current flow
                Success = true,
                CreatedAt = DateTime.UtcNow
            };

            var position = 1;
            foreach (var rec in result.Recommendations)
            {
                var item = new SemanticRecommendationItem
                {
                    BoatListingId = rec.BoatId,
                    ItemId = $"item-{rec.BoatId}-{DateTime.UtcNow.Ticks}",
                    SimilarityScore = rec.MatchScore / 100m, // Convert from 0-100 to 0-1
                    RelevanceScore = rec.RecommendationScore / 100m,
                    InvestmentScore = rec.ValueScore / 100m,
                    ConfidenceScore = rec.RecommendationScore / 100m,
                    RankingPosition = position++,
                    RecommendationReasonsJson = JsonSerializer.Serialize(rec.MatchReasons),
                    Reasons = JsonSerializer.Serialize(rec.MatchReasons),
                    CreatedAt = DateTime.UtcNow,
                    EffectivenessScore = 0.5m // Start with neutral effectiveness
                };

                dbResult.RecommendationItems.Add(item);
            }

            // Use transaction wrapped in execution strategy to support SQL Server retry logic
            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    _context.SemanticRecommendationResults.Add(dbResult);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }
            });

            _logger.LogInformation(
                "Saved recommendation result {ResultId} with {Count} items for user {UserId}",
                dbResult.Id, dbResult.TotalRecommendations, userId);

            return dbResult.Id;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error saving recommendation result for user {AspNetUserId}", aspNetUserId);
            throw;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error saving recommendation result for user {AspNetUserId}", aspNetUserId);
            throw;
        }
    }

    public async Task<SemanticRecommendationResult?> GetLatestRecommendationResultAsync(
        string aspNetUserId,
        string? recommendationType = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var query = _context.SemanticRecommendationResults
                .Include(r => r.RecommendationItems)
                    .ThenInclude(i => i.BoatListing)
                .Where(r => r.UserId == userId)
                .Where(r => r.Success);

            if (!string.IsNullOrEmpty(recommendationType))
            {
                var type = ParseRecommendationType(recommendationType);
                query = query.Where(r => r.RecommendationType == type);
            }

            return await query
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error getting latest recommendation for user {AspNetUserId}", aspNetUserId);
            return null;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Invalid query state getting latest recommendation for user {AspNetUserId}", aspNetUserId);
            return null;
        }
    }

    public async Task<List<SemanticRecommendationResult>> GetRecommendationHistoryAsync(
        string aspNetUserId,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            return await _context.SemanticRecommendationResults
                .Include(r => r.RecommendationItems)
                .Where(r => r.UserId == userId)
                .Where(r => r.Success)
                .OrderByDescending(r => r.CreatedAt)
                .Take(limit)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting recommendation history for user {AspNetUserId}", aspNetUserId);
            return new List<SemanticRecommendationResult>();
        }
    }

    public async Task<bool> RecordFeedbackAsync(
        int recommendationItemId,
        decimal feedbackScore,
        string? feedbackType = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(i => i.Id == recommendationItemId, cancellationToken);

            if (item == null)
            {
                _logger.LogWarning("Recommendation item {ItemId} not found for feedback", recommendationItemId);
                return false;
            }

            item.UserFeedbackScore = feedbackScore;
            item.LastInteractionAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            var adjustedEffectiveness = item.EffectivenessScore + (feedbackScore * 0.2m);
            item.EffectivenessScore = Math.Max(0m, Math.Min(1m, adjustedEffectiveness));

            if (!string.IsNullOrEmpty(feedbackType))
            {
                var feedbackData = new Dictionary<string, object>
                {
                    ["type"] = feedbackType,
                    ["score"] = feedbackScore,
                    ["timestamp"] = DateTime.UtcNow
                };

                List<Dictionary<string, object>> existingFeedback;
                if (string.IsNullOrEmpty(item.FeedbackMetadata))
                {
                    existingFeedback = new List<Dictionary<string, object>>();
                }
                else
                {
                    try
                    {
                        existingFeedback = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(item.FeedbackMetadata) ?? new();
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(ex,
                            "Malformed FeedbackMetadata on recommendation item {ItemId}, resetting: {Raw}",
                            recommendationItemId, item.FeedbackMetadata);
                        existingFeedback = new List<Dictionary<string, object>>();
                    }
                }

                existingFeedback.Add(feedbackData);
                item.FeedbackMetadata = JsonSerializer.Serialize(existingFeedback);
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogDebug("Recorded feedback for recommendation item {ItemId}: score={Score}",
                recommendationItemId, feedbackScore);

            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error recording feedback for recommendation item {ItemId}", recommendationItemId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error recording feedback for recommendation item {ItemId}", recommendationItemId);
            return false;
        }
    }

    public async Task<bool> MarkAsViewedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(i => i.Id == recommendationItemId, cancellationToken);

            if (item == null) return false;

            item.IsViewed = true;
            item.InteractionCount++;
            item.LastInteractionAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            // Slight positive effectiveness for views
            item.EffectivenessScore = Math.Min(1m, item.EffectivenessScore + 0.02m);

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error marking recommendation item {ItemId} as viewed", recommendationItemId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error marking recommendation item {ItemId} as viewed", recommendationItemId);
            return false;
        }
    }

    public async Task<bool> MarkAsClickedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(i => i.Id == recommendationItemId, cancellationToken);

            if (item == null) return false;

            item.IsClicked = true;
            item.IsViewed = true; // Click implies view
            item.InteractionCount++;
            item.LastInteractionAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            // Positive effectiveness for clicks
            item.EffectivenessScore = Math.Min(1m, item.EffectivenessScore + 0.1m);

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error marking recommendation item {ItemId} as clicked", recommendationItemId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error marking recommendation item {ItemId} as clicked", recommendationItemId);
            return false;
        }
    }

    public async Task<bool> MarkAsLikedAsync(
        int recommendationItemId,
        bool isLiked,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(i => i.Id == recommendationItemId, cancellationToken);

            if (item == null) return false;

            item.IsLiked = isLiked;
            item.InteractionCount++;
            item.LastInteractionAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            // Strong effectiveness signal for likes
            if (isLiked)
                item.EffectivenessScore = Math.Min(1m, item.EffectivenessScore + 0.2m);
            else
                item.EffectivenessScore = Math.Max(0m, item.EffectivenessScore - 0.1m);

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error marking recommendation item {ItemId} liked status", recommendationItemId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error marking recommendation item {ItemId} liked status", recommendationItemId);
            return false;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetItemsNeedingFeedbackAsync(
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Get items that have interactions but haven't been sent to Python for learning yet
            return await _context.SemanticRecommendationItems
                .Where(i => i.IsClicked && !i.FeedbackSentAt.HasValue)
                .OrderByDescending(i => i.LastInteractionAt)
                .Take(limit)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting items needing feedback");
            return new List<SemanticRecommendationItem>();
        }
    }

    public async Task<RecommendationEffectivenessMetrics> GetEffectivenessMetricsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var sinceDate = since ?? DateTime.UtcNow.AddDays(-30);

            var items = await _context.SemanticRecommendationResults
                .Where(r => r.UserId == userId && r.CreatedAt >= sinceDate)
                .SelectMany(r => r.RecommendationItems)
                .ToListAsync(cancellationToken);

            if (!items.Any())
            {
                return new RecommendationEffectivenessMetrics();
            }

            return new RecommendationEffectivenessMetrics
            {
                TotalRecommendations = items.Count,
                ViewedCount = items.Count(i => i.IsViewed),
                ClickedCount = items.Count(i => i.IsClicked),
                LikedCount = items.Count(i => i.IsLiked),
                FeedbackCount = items.Count(i => i.UserFeedbackScore.HasValue),
                AverageConfidenceScore = items.Average(i => i.ConfidenceScore),
                AverageEffectivenessScore = items.Average(i => i.EffectivenessScore),
                ClickThroughRate = items.Count > 0 ? (decimal)items.Count(i => i.IsClicked) / items.Count : 0,
                LikeRate = items.Count > 0 ? (decimal)items.Count(i => i.IsLiked) / items.Count : 0,
                PositiveFeedbackRate = items.Count(i => i.UserFeedbackScore.HasValue) > 0
                    ? items.Where(i => i.UserFeedbackScore.HasValue)
                           .Count(i => i.UserFeedbackScore > 0) /
                      (decimal)items.Count(i => i.UserFeedbackScore.HasValue)
                    : 0,
                EarliestRecommendation = items.Min(i => i.CreatedAt),
                LatestRecommendation = items.Max(i => i.CreatedAt)
            };
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting effectiveness metrics for user {AspNetUserId}", aspNetUserId);
            return new RecommendationEffectivenessMetrics();
        }
    }

    public async Task<int> CleanupOldRecommendationsAsync(
        int retentionDays = 90,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);

            // Delete old results (items will cascade delete)
            var deletedCount = await _context.SemanticRecommendationResults
                .Where(r => r.CreatedAt < cutoffDate)
                .ExecuteDeleteAsync(cancellationToken);

            _logger.LogInformation(
                "Cleaned up {Count} recommendation results older than {Days} days",
                deletedCount, retentionDays);

            return deletedCount;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error cleaning up old recommendations");
            return 0;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error cleaning up old recommendations");
            return 0;
        }
    }

    private static RecommendationType ParseRecommendationType(string type)
    {
        return type.ToLower() switch
        {
            "personalized" => RecommendationType.Personalized,
            "similar" => RecommendationType.Similar,
            "trending" => RecommendationType.Trending,
            "best_value" or "bestvalue" => RecommendationType.BestValue,
            "investment" => RecommendationType.Investment,
            "seasonal" => RecommendationType.Seasonal,
            "market_based" or "marketbased" => RecommendationType.MarketBased,
            _ => RecommendationType.Personalized
        };
    }

    // ========== Adaptive Learning Sync Methods ==========

    public async Task<bool> RecordRejectionAsync(
        string aspNetUserId,
        int boatListingId,
        int? recommendationItemId = null,
        string? reason = null,
        string? rejectionCategory = null,
        string? source = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var existingRejection = await _context.UserRejections
                .AnyAsync(r => r.UserId == userId && r.BoatListingId == boatListingId, cancellationToken);

            if (existingRejection)
            {
                _logger.LogDebug("User {UserId} already rejected boat {BoatId}", userId, boatListingId);
                return true; // Already rejected, consider it a success
            }

            var rejection = new UserRejection
            {
                UserId = userId,
                BoatListingId = boatListingId,
                RecommendationItemId = recommendationItemId,
                Reason = reason,
                RejectionCategory = rejectionCategory,
                Source = source,
                RejectedAt = DateTime.UtcNow,
                IsProcessed = false
            };

            _context.UserRejections.Add(rejection);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Recorded rejection for user {UserId}, boat {BoatId}, category: {Category}",
                userId, boatListingId, rejectionCategory ?? "unspecified");

            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error recording rejection for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error recording rejection for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
    }

    public async Task<List<int>> GetUserRejectedBoatIdsAsync(
        string aspNetUserId,
        int? maxDaysAgo = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var query = _context.UserRejections
                .Where(r => r.UserId == userId);

            if (maxDaysAgo.HasValue)
            {
                var cutoffDate = DateTime.UtcNow.AddDays(-maxDaysAgo.Value);
                query = query.Where(r => r.RejectedAt >= cutoffDate);
            }

            return await query
                .Select(r => r.BoatListingId)
                .Distinct()
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting rejected boat IDs for user {AspNetUserId}", aspNetUserId);
            return new List<int>();
        }
    }

    public async Task<List<UserRejectionDto>> GetUserRejectionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var query = _context.UserRejections
                .Where(r => r.UserId == userId);

            if (since.HasValue)
            {
                query = query.Where(r => r.RejectedAt >= since.Value);
            }

            return await query
                .OrderByDescending(r => r.RejectedAt)
                .Select(r => new UserRejectionDto
                {
                    UserId = r.UserId,
                    AspNetUserId = aspNetUserId,
                    BoatListingId = r.BoatListingId,
                    RecommendationItemId = r.RecommendationItemId,
                    Reason = r.Reason,
                    RejectionCategory = r.RejectionCategory,
                    RejectedAt = r.RejectedAt,
                    Source = r.Source
                })
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting rejections for user {AspNetUserId}", aspNetUserId);
            return new List<UserRejectionDto>();
        }
    }

    public async Task<bool> RecordInteractionAsync(
        string aspNetUserId,
        int boatListingId,
        string interactionType,
        decimal? interactionScore = null,
        int? recommendationItemId = null,
        string? source = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            var score = interactionScore ?? CalculateInteractionScore(interactionType);

            var interaction = new UserInteractionRecord
            {
                UserId = userId,
                BoatListingId = boatListingId,
                InteractionType = interactionType,
                InteractionScore = score,
                Timestamp = DateTime.UtcNow,
                RecommendationItemId = recommendationItemId,
                Source = source,
                SessionId = sessionId
            };

            _context.UserInteractionRecords.Add(interaction);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogDebug(
                "Recorded interaction for user {UserId}, boat {BoatId}, type: {Type}, score: {Score}",
                userId, boatListingId, interactionType, score);

            return true;
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "DB error recording interaction for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error recording interaction for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
    }

    public async Task<List<UserInteractionDto>> GetRecentInteractionsAsync(
        DateTime since,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.UserInteractionRecords
                .Include(r => r.User)
                .Where(r => r.Timestamp >= since)
                .OrderByDescending(r => r.Timestamp);

            IQueryable<UserInteractionRecord> limitedQuery = limit.HasValue
                ? query.Take(limit.Value)
                : query;

            return await limitedQuery
                .Select(r => new UserInteractionDto
                {
                    UserId = r.UserId,
                    AspNetUserId = r.User != null ? r.User.AspNetUserId : "",
                    BoatListingId = r.BoatListingId,
                    InteractionType = r.InteractionType,
                    InteractionScore = r.InteractionScore,
                    Timestamp = r.Timestamp,
                    RecommendationItemId = r.RecommendationItemId,
                    Source = r.Source,
                    SessionId = r.SessionId
                })
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting recent interactions since {Since}", since);
            return new List<UserInteractionDto>();
        }
    }

    public async Task<List<UserInteractionDto>> GetUserInteractionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            var query = _context.UserInteractionRecords
                .Where(r => r.UserId == userId);

            if (since.HasValue)
            {
                query = query.Where(r => r.Timestamp >= since.Value);
            }

            var orderedQuery = query.OrderByDescending(r => r.Timestamp);
            IQueryable<UserInteractionRecord> limitedQuery = limit.HasValue
                ? orderedQuery.Take(limit.Value)
                : orderedQuery;

            return await limitedQuery
                .Select(r => new UserInteractionDto
                {
                    UserId = r.UserId,
                    AspNetUserId = aspNetUserId,
                    BoatListingId = r.BoatListingId,
                    InteractionType = r.InteractionType,
                    InteractionScore = r.InteractionScore,
                    Timestamp = r.Timestamp,
                    RecommendationItemId = r.RecommendationItemId,
                    Source = r.Source,
                    SessionId = r.SessionId
                })
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!IsTransientException(ex))
        {
            _logger.LogError(ex, "Error getting interactions for user {AspNetUserId}", aspNetUserId);
            return new List<UserInteractionDto>();
        }
    }

    public async Task<bool> HasUserRejectedBoatAsync(
        string aspNetUserId,
        int boatListingId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            return await _context.UserRejections
                .AnyAsync(r => r.UserId == userId && r.BoatListingId == boatListingId, cancellationToken);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error checking rejection status for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Invalid query state checking rejection for user {AspNetUserId}, boat {BoatId}",
                aspNetUserId, boatListingId);
            return false;
        }
    }

    /// <summary>
    /// Determines whether an exception represents a transient error that should be retried
    /// rather than silently returning a default value.
    /// </summary>
    private static bool IsTransientException(Exception ex)
    {
        // Check for SQL Server transient errors (timeout, connection, deadlock)
        var transientSqlErrorCodes = new[] { 2, 53, 121, 233, 997, 1205, 1222, 8645, 8651, 20 };

        if (ex is SqlException sqlEx)
            return transientSqlErrorCodes.Contains(sqlEx.Number);

        if (ex.InnerException is SqlException innerSqlEx)
            return transientSqlErrorCodes.Contains(innerSqlEx.Number);

        // Timeout exceptions are transient
        if (ex is TimeoutException or TaskCanceledException { InnerException: TimeoutException })
            return true;

        // InvalidOperationException from connection pool exhaustion
        if (ex is InvalidOperationException && ex.Message.Contains("pool", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static decimal CalculateInteractionScore(string interactionType)
    {
        return interactionType.ToLower() switch
        {
            "like" => 1.0m,
            "recommendation_like" => 1.0m,
            "click" => 0.6m,
            "recommendation_click" => 0.6m,
            "view" => 0.3m,
            "recommendation_view" => 0.3m,
            "impression" => 0.1m,
            "recommendation_impression" => 0.1m,
            "positive_feedback" => 0.9m,
            "recommendation_positive_feedback" => 0.9m,
            "dislike" => -0.5m,
            "negative_feedback" => -0.5m,
            "recommendation_negative_feedback" => -0.5m,
            "favorite" => 1.0m,
            "unfavorite" => -0.3m,
            "detailed_view" => 0.5m,
            "compare" => 0.4m,
            _ => 0.5m
        };
    }
}
