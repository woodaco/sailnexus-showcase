using SailNexus.DTOs.Boats;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services;

/// <summary>
/// Service interface for persisting and retrieving recommendation results.
/// Handles storage of personalized user recommendations and their feedback.
/// </summary>
public interface IRecommendationPersistenceService
{
    Task<int> SaveRecommendationResultAsync(
        string aspNetUserId,
        RecommendationResult result,
        string recommendationType = "personalized",
        string context = "buyer",
        CancellationToken cancellationToken = default);
    Task<SemanticRecommendationResult?> GetLatestRecommendationResultAsync(
        string aspNetUserId,
        string? recommendationType = null,
        CancellationToken cancellationToken = default);
    Task<List<SemanticRecommendationResult>> GetRecommendationHistoryAsync(
        string aspNetUserId,
        int limit = 10,
        CancellationToken cancellationToken = default);

    Task<bool> RecordFeedbackAsync(
        int recommendationItemId,
        decimal feedbackScore,
        string? feedbackType = null,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAsViewedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAsClickedAsync(
        int recommendationItemId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAsLikedAsync(
        int recommendationItemId,
        bool isLiked,
        CancellationToken cancellationToken = default);
    Task<List<SemanticRecommendationItem>> GetItemsNeedingFeedbackAsync(
        int limit = 100,
        CancellationToken cancellationToken = default);
    Task<RecommendationEffectivenessMetrics> GetEffectivenessMetricsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cleans up old recommendation results based on retention policy.
    /// </summary>
    Task<int> CleanupOldRecommendationsAsync(
        int retentionDays = 90,
        CancellationToken cancellationToken = default);

    // ========== Adaptive Learning Sync Methods ==========

    Task<bool> RecordRejectionAsync(
        string aspNetUserId,
        int boatListingId,
        int? recommendationItemId = null,
        string? reason = null,
        string? rejectionCategory = null,
        string? source = null,
        CancellationToken cancellationToken = default);

    Task<List<int>> GetUserRejectedBoatIdsAsync(
        string aspNetUserId,
        int? maxDaysAgo = null,
        CancellationToken cancellationToken = default);

    Task<List<UserRejectionDto>> GetUserRejectionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        CancellationToken cancellationToken = default);

    Task<bool> RecordInteractionAsync(
        string aspNetUserId,
        int boatListingId,
        string interactionType,
        decimal? interactionScore = null,
        int? recommendationItemId = null,
        string? source = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default);
    Task<List<UserInteractionDto>> GetRecentInteractionsAsync(
        DateTime since,
        int? limit = null,
        CancellationToken cancellationToken = default);
    Task<List<UserInteractionDto>> GetUserInteractionsAsync(
        string aspNetUserId,
        DateTime? since = null,
        int? limit = null,
        CancellationToken cancellationToken = default);

    Task<bool> HasUserRejectedBoatAsync(
        string aspNetUserId,
        int boatListingId,
        CancellationToken cancellationToken = default);
}
public class UserRejectionDto
{
    public int UserId { get; set; }
    public string AspNetUserId { get; set; } = "";
    public int BoatListingId { get; set; }
    public int? RecommendationItemId { get; set; }
    public string? Reason { get; set; }
    public string? RejectionCategory { get; set; }
    public DateTime RejectedAt { get; set; }
    public string? Source { get; set; }
}
public class UserInteractionDto
{
    public int UserId { get; set; }
    public string AspNetUserId { get; set; } = "";
    public int BoatListingId { get; set; }
    public string InteractionType { get; set; } = "";
    public decimal InteractionScore { get; set; }
    public DateTime Timestamp { get; set; }
    public int? RecommendationItemId { get; set; }
    public string? Source { get; set; }
    public string? SessionId { get; set; }
}

/// <summary>
/// Metrics for measuring recommendation effectiveness
/// </summary>
public class RecommendationEffectivenessMetrics
{
    public int TotalRecommendations { get; set; }
    public int ViewedCount { get; set; }
    public int ClickedCount { get; set; }
    public int LikedCount { get; set; }
    public int FeedbackCount { get; set; }
    public decimal AverageConfidenceScore { get; set; }
    public decimal AverageEffectivenessScore { get; set; }
    public decimal ClickThroughRate { get; set; }
    public decimal LikeRate { get; set; }
    public decimal PositiveFeedbackRate { get; set; }
    public DateTime? EarliestRecommendation { get; set; }
    public DateTime? LatestRecommendation { get; set; }
}
