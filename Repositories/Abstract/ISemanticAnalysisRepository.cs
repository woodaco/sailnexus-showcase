using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing semantic analysis results
/// </summary>
public interface ISemanticAnalysisRepository : IGenericRepository<SemanticAnalysisResult>
{
    /// <summary>
    /// Get analysis results by scraper run ID
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetByScraperRunAsync(int scraperRunId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis results by scraper ID
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetByScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis result by analysis ID
    /// </summary>
    Task<SemanticAnalysisResult?> GetByAnalysisIdAsync(string analysisId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent analysis results with optional limit
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Search analysis results with filters
    /// </summary>
    Task<List<SemanticAnalysisResult>> SearchAsync(
        string? searchTerm = null,
        List<SemanticAnalysisType>? analysisTypes = null,
        List<int>? scraperIds = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool? successOnly = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis results by success status
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetBySuccessStatusAsync(bool success, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis results by analysis type
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetByAnalysisTypeAsync(SemanticAnalysisType analysisType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis results with confidence score above threshold
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetByMinConfidenceAsync(decimal minConfidence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis results created within date range
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetByDateRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis statistics for dashboard
    /// </summary>
    Task<Dictionary<string, object>> GetAnalysisStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get analysis type breakdown
    /// </summary>
    Task<Dictionary<string, int>> GetAnalysisTypeBreakdownAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get success rates by analysis type
    /// </summary>
    Task<Dictionary<string, decimal>> GetSuccessRatesByAnalysisTypeAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get performance trends over time
    /// </summary>
    Task<List<Dictionary<string, object>>> GetPerformanceTrendsAsync(DateTime fromDate, DateTime toDate, string groupBy = "day", CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete old analysis results beyond retention period
    /// </summary>
    Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get running analyses
    /// </summary>
    Task<List<SemanticAnalysisResult>> GetRunningAnalysesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Update analysis progress
    /// </summary>
    Task<bool> UpdateAnalysisProgressAsync(string analysisId, Dictionary<string, object> progress, CancellationToken cancellationToken = default);

    /// <summary>
    /// Promotes a completed Clustering analysis to be the active one that backs
    /// the Market Map. Atomically:
    ///   1. Demotes any previously-active Clustering analysis (IsActiveAnalysis=false).
    ///   2. Demotes its cluster items (IsPrimary=false).
    ///   3. Promotes the new analysis (IsActiveAnalysis=true).
    ///   4. Promotes its cluster items (IsPrimary=true) for boats not already
    ///      claimed by another active row.
    /// Wrapped in a single database transaction so the filtered unique index
    /// on (IsActiveAnalysis, AnalysisType) never sees two true rows at once.
    /// </summary>
    Task PromoteToActiveAnalysisAsync(int analysisResultId, CancellationToken cancellationToken = default);
}
