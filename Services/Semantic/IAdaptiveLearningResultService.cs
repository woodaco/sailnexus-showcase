using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + read surface for <see cref="AdaptiveLearningResult"/> rows
/// (one row per learning session). Statistics aggregator
/// <see cref="GetLearningSystemStatisticsAsync"/> is kept here because
/// it's a session-level rollup; rule-level CRUD lives on
/// <see cref="IAdaptiveLearningRuleService"/>.
/// </summary>
public interface IAdaptiveLearningResultService
{
    Task<AdaptiveLearningResultDto?> GetLearningResultAsync(int id);
    Task<List<AdaptiveLearningResultDto>> GetLearningResultsByRunAsync(int scraperRunId);
    Task<List<AdaptiveLearningResultDto>> GetLearningResultsByScraperAsync(int scraperId, int limit = 50);
    Task<AdaptiveLearningResultDto> CreateLearningResultAsync(AdaptiveLearningResult result);
    Task<bool> UpdateLearningResultAsync(int id, AdaptiveLearningResult result);
    Task<bool> DeleteLearningResultAsync(int id);
    Task<LearningSystemStatisticsDto> GetLearningSystemStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null);
}
