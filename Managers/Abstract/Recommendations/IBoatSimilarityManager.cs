// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns boat-to-boat similarity (embedding-aware) and the
// "trending boats" feed surfaced on the dashboard.

using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IBoatSimilarityManager
{
    Task<List<SimilarBoat>> FindSimilarBoatsAsync(
        int boatId,
        int count = 10,
        CancellationToken cancellationToken = default);

    Task<List<BoatRecommendationDto>> GetTrendingBoatsAsync(
        int count = 20,
        CancellationToken cancellationToken = default);
}
