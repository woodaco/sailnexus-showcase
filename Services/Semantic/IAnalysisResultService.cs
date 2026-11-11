using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + paged reads over <see cref="SemanticAnalysisResult"/>. Split out
/// of the legacy ISemanticIntelligenceService god-interface during T-0688
/// to give callers a narrow contract that owns only the analysis-result
/// persistence surface — no clusters, no learning, no patterns.
/// </summary>
public interface IAnalysisResultService
{
    Task<SemanticAnalysisResultDto?> GetAnalysisResultAsync(int id);
    Task<List<SemanticAnalysisResultDto>> GetAnalysisResultsByRunAsync(int scraperRunId);
    Task<List<SemanticAnalysisResultDto>> GetAnalysisResultsByScraperAsync(int scraperId, int limit = 50);
    Task<List<SemanticAnalysisResultDto>> GetRecentAnalysisResultsAsync(int limit = 20);
    Task<List<SemanticAnalysisResultDto>> GetSemanticAnalysisResultsAsync(int skip = 0, int take = 50);
    Task<SemanticAnalysisResultDto> CreateAnalysisResultAsync(SemanticAnalysisResult result);
    Task<bool> UpdateAnalysisResultAsync(int id, SemanticAnalysisResult result);
    Task<bool> DeleteAnalysisResultAsync(int id);
}
