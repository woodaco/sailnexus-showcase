using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// CRUD + read surface for <see cref="SemanticRecommendationResult"/> rows.
/// Hydrating reads (Get / GetByRun / GetByScraper) compose per-user
/// preferences + market context + related-searches through
/// <c>IUserPreferenceAggregationService</c> and <c>IMarketContextService</c>;
/// callers that only need item-level reads/writes should take
/// <see cref="IRecommendationItemService"/> instead.
/// </summary>
public interface IRecommendationResultService
{
    Task<SemanticRecommendationResultDto?> GetRecommendationResultAsync(int id);
    Task<List<SemanticRecommendationResultDto>> GetRecommendationsByRunAsync(int scraperRunId);
    Task<List<SemanticRecommendationResultDto>> GetRecommendationsByScraperAsync(int scraperId, int limit = 50);
    Task<List<SemanticRecommendationResultDto>> GetAllSemanticRecommendationResultsAsync();
    Task<SemanticRecommendationResultDto> CreateRecommendationResultAsync(SemanticRecommendationResult result);
    Task<bool> UpdateRecommendationResultAsync(int id, SemanticRecommendationResult result);
    Task<bool> DeleteRecommendationResultAsync(int id);
}
