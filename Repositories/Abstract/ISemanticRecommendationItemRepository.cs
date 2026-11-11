using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing semantic recommendation items
/// </summary>
public interface ISemanticRecommendationItemRepository : IGenericRepository<SemanticRecommendationItem>
{
    /// <summary>
    /// Get recommendation items by recommendation result ID
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetByRecommendationResultAsync(int recommendationResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items by boat listing ID
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetByBoatListingAsync(int boatListingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items by confidence score range
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items by reasons
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetByReasonsAsync(string[] reasons, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get top recommendation items by confidence score
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetTopByConfidenceAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Track user interaction with a recommendation item
    /// </summary>
    Task<bool> TrackInteractionAsync(int recommendationItemId, string interactionType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update recommendation feedback
    /// </summary>
    Task<bool> UpdateFeedbackAsync(int recommendationItemId, string feedbackType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items with user feedback
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetWithFeedbackAsync(string feedbackType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items by interaction type
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetByInteractionTypeAsync(string interactionType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation item statistics
    /// </summary>
    Task<Dictionary<string, object>> GetItemStatisticsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get most interacted recommendation items
    /// </summary>
    Task<List<SemanticRecommendationItem>> GetMostInteractedAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation items effectiveness by type
    /// </summary>
    Task<Dictionary<string, decimal>> GetEffectivenessByTypeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Find similar recommendation items
    /// </summary>
    Task<List<SemanticRecommendationItem>> FindSimilarItemsAsync(int itemId, int limit = 5, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete recommendation items with low performance
    /// </summary>
    Task<int> DeleteLowPerformanceItemsAsync(decimal minEffectiveness, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete orphaned items without recommendation results
    /// </summary>
    Task<int> DeleteOrphanedItemsAsync(CancellationToken cancellationToken = default);
}
