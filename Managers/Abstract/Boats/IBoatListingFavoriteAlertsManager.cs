using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Favorite-bound alert subscriptions: query existing alerts on a user's
/// favorites, create per-favorite BoatWatch subscriptions, soft-delete
/// them, and create the bulk "similar to my favorites" subscription
/// (Pro+). Extracted from the IBoatListingsManager god-interface as part
/// of T-0688 (Wave G).
/// </summary>
public interface IBoatListingFavoriteAlertsManager
{
    Task<List<FavoriteWithAlertDto>> GetFavoritesWithAlertsAsync(int userId, CancellationToken ct = default);

    Task<FavoriteAlertResponse> CreateFavoriteAlertAsync(int userId, int favoriteId, CancellationToken ct = default);

    Task<bool> DeleteFavoriteAlertAsync(int userId, int favoriteId, CancellationToken ct = default);

    Task<FavoriteAlertResponse> CreateSimilarToFavoritesAlertAsync(int userId, decimal similarityThreshold, CancellationToken ct = default);
}
