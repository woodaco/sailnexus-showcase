using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing market intelligence results
/// </summary>
public interface IMarketIntelligenceRepository : IGenericRepository<MarketIntelligenceResult>
{
    /// <summary>
    /// Get market intelligence results by analysis result ID
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence results by market category
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByMarketCategoryAsync(string marketCategory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent market intelligence results
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence results by confidence score range
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence results with insights containing specific keywords
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByInsightKeywordsAsync(string[] keywords, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence trends over time
    /// </summary>
    Task<List<Dictionary<string, object>>> GetMarketTrendsAsync(DateTime fromDate, DateTime toDate, string? category = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market forecast data for a category
    /// </summary>
    Task<List<Dictionary<string, object>>> GetMarketForecastAsync(string marketCategory, int forecastDays = 30, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get competitive analysis data
    /// </summary>
    Task<Dictionary<string, object>> GetCompetitiveAnalysisAsync(List<string> competitorIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence statistics
    /// </summary>
    Task<Dictionary<string, object>> GetMarketStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get insights by priority level
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByInsightPriorityAsync(string priority, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence by data points analyzed range
    /// </summary>
    Task<List<MarketIntelligenceResult>> GetByDataPointsRangeAsync(int minDataPoints, int maxDataPoints, CancellationToken cancellationToken = default);

    /// <summary>
    /// Search market intelligence results
    /// </summary>
    Task<List<MarketIntelligenceResult>> SearchAsync(
        string? searchTerm = null,
        List<string>? marketCategories = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minConfidence = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get top market categories by intelligence count
    /// </summary>
    Task<Dictionary<string, int>> GetTopMarketCategoriesAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get market intelligence insights summary
    /// </summary>
    Task<List<Dictionary<string, object>>> GetInsightsSummaryAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete old market intelligence results beyond retention period
    /// </summary>
    Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default);
}
