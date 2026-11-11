// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns the personalized recommendation pipeline only —
// the dense scoring orchestration that fans out into pricing / behavior /
// similarity / market-timing / seasonal / deal / AI helpers and ends with
// the optional Python semantic blend.

using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IPersonalizedRecommendationManager
{
    Task<RecommendationResult> GetPersonalizedRecommendationsAsync(
        string userId,
        RecommendationRequest request,
        CancellationToken cancellationToken = default);
}
