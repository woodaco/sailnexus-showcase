using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Cross-cutting analytics + search over the semantic intelligence
/// tables — keeps trend / breakdown / paged-search reads off the
/// per-entity CRUD services.
/// </summary>
public interface ISemanticAnalyticsService
{
    Task<List<SemanticAnalysisResultDto>> SearchAnalysisResultsAsync(
        string? searchTerm = null,
        List<SemanticAnalysisType>? analysisTypes = null,
        List<int>? scraperIds = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        bool? successOnly = null,
        int skip = 0,
        int take = 50);

    Task<List<SemanticClusterDto>> SearchClustersAsync(
        string? searchTerm = null,
        string? marketCategory = null,
        decimal? minCoherenceScore = null,
        int? minSize = null,
        int skip = 0,
        int take = 50);

    Task<Dictionary<string, object>> GetAnalyticsDataAsync(DateTime fromDate, DateTime toDate);
    Task<List<Dictionary<string, object>>> GetPerformanceTrendsAsync(DateTime fromDate, DateTime toDate, string groupBy = "day");
    Task<Dictionary<string, int>> GetAnalysisTypeBreakdownAsync(DateTime? fromDate = null, DateTime? toDate = null);
    Task<Dictionary<string, decimal>> GetSuccessRatesByAnalysisTypeAsync(DateTime? fromDate = null, DateTime? toDate = null);
}
