using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Personalized listing-recommendation feed sourced from
/// RecommendationEngine + UserPreferences. Extracted from the
/// IBoatListingsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingRecommendationsManager
{
    Task<List<BoatListingDto>> GetRecommendationsAsync(RecommendationRequest request, string userId, CancellationToken ct = default);
}
