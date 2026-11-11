using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Per-item reads + writes on <see cref="SemanticRecommendationItem"/>,
/// plus user-feedback updates and aggregated recommendation statistics.
/// Sister narrow interface <see cref="IRecommendationResultService"/>
/// owns the result-container CRUD.
/// </summary>
public interface IRecommendationItemService
{
    Task<List<SemanticRecommendationItemDto>> GetRecommendationItemsAsync(int recommendationResultId);
    Task<bool> UpdateRecommendationFeedbackAsync(UpdateRecommendationFeedbackRequest request);
    Task<RecommendationStatisticsDto> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null);
    Task<SemanticRecommendationItemDto> CreateSemanticRecommendationItemAsync(SemanticRecommendationItem item);
    Task<List<SemanticRecommendationItemDto>> CreateSemanticRecommendationItemsAsync(List<SemanticRecommendationItem> items);
}
