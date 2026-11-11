using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing semantic recommendation results
/// </summary>
public interface ISemanticRecommendationRepository : IGenericRepository<SemanticRecommendationResult>
{
    /// <summary>
    /// Get recommendation results by analysis result ID
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation results by recommendation type
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetByRecommendationTypeAsync(string recommendationType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation results by user preferences
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetByUserPreferencesAsync(string userPreferences, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation results with confidence score above threshold
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetByMinConfidenceAsync(decimal minConfidence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent recommendation results
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation results by context
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetByContextAsync(string context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get personalized recommendations for a user
    /// </summary>
    Task<List<SemanticRecommendationResult>> GetPersonalizedRecommendationsAsync(string userId, Dictionary<string, object> preferences, int maxRecommendations = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation statistics
    /// </summary>
    Task<Dictionary<string, object>> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get user recommendation statistics
    /// </summary>
    Task<Dictionary<string, object>> GetUserRecommendationStatsAsync(string userId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Search recommendation results
    /// </summary>
    Task<List<SemanticRecommendationResult>> SearchAsync(
        string? searchTerm = null,
        List<string>? recommendationTypes = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minConfidence = null,
        string? context = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation type distribution
    /// </summary>
    Task<Dictionary<string, int>> GetRecommendationTypeDistributionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recommendation effectiveness metrics
    /// </summary>
    Task<Dictionary<string, decimal>> GetEffectivenessMetricsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete old recommendation results beyond retention period
    /// </summary>
    Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default);
}
