using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing adaptive learning results and rules
/// </summary>
public interface IAdaptiveLearningRepository : IGenericRepository<AdaptiveLearningResult>
{
    /// <summary>
    /// Get learning results by analysis result ID
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning results by learning value range
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetByLearningValueRangeAsync(decimal minLearningValue, decimal maxLearningValue, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning results with performance improvement above threshold
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetByMinPerformanceImprovementAsync(decimal minImprovement, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent learning results
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning results by patterns discovered range
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetByPatternsDiscoveredRangeAsync(int minPatterns, int maxPatterns, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning statistics for system performance
    /// </summary>
    Task<Dictionary<string, object>> GetLearningStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get performance improvement trends over time
    /// </summary>
    Task<List<Dictionary<string, object>>> GetPerformanceImprovementTrendsAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning effectiveness by analysis type
    /// </summary>
    Task<Dictionary<string, decimal>> GetLearningEffectivenessByTypeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Search learning results
    /// </summary>
    Task<List<AdaptiveLearningResult>> SearchAsync(
        string? searchTerm = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minLearningValue = null,
        decimal? minPerformanceImprovement = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get top learning results by performance improvement
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetTopByPerformanceImprovementAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning results with recommendations
    /// </summary>
    Task<List<AdaptiveLearningResult>> GetWithRecommendationsAsync(CancellationToken cancellationToken = default);

    // GenerateLearningRecommendationsAsync was removed — recommendations are
    // now produced by composable providers (see CLAUDE.md § Adaptive Learning
    // Recommendations + Insights). Call IAdaptiveLearningRecommendationGenerator.

    /// <summary>
    /// Delete old learning results beyond retention period
    /// </summary>
    Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default);
}
