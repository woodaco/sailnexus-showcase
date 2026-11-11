using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + search over <see cref="PatternRecognitionResult"/>. Independent
/// from the analysis-result lifecycle (patterns can outlive their
/// originating analysis), so the narrow interface stands alone.
/// </summary>
public interface IPatternRecognitionService
{
    Task<PatternRecognitionResultDto?> GetPatternRecognitionResultAsync(int id);
    Task<List<PatternRecognitionResultDto>> GetPatternsByAnalysisResultAsync(int analysisResultId);
    Task<List<PatternRecognitionResultDto>> GetActivePatternsByTypeAsync(string patternType);
    Task<List<PatternRecognitionResultDto>> SearchPatternsAsync(
        string? searchTerm = null,
        string? patternType = null,
        string? patternCategory = null,
        decimal? minConfidenceScore = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int skip = 0,
        int take = 50);
    Task<PatternRecognitionResultDto> CreatePatternRecognitionResultAsync(PatternRecognitionResult pattern);
    Task<bool> UpdatePatternRecognitionResultAsync(int id, PatternRecognitionResult pattern);
    Task<bool> DeletePatternRecognitionResultAsync(int id);
}
