using SailNexus.Models.Listings;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Listing-level UserFavorites + the BoatWatch auto-subscriptions that
/// are created/cascade-deleted with each favorite. Extracted from the
/// IBoatListingsManager god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingFavoritesManager
{
    Task AddToFavoritesAsync(int boatListingId, string userId, string? notes, CancellationToken ct = default);

    Task RemoveFromFavoritesAsync(int boatListingId, string userId, CancellationToken ct = default);

    /// <summary>
    /// Updates the interest status (Watching/Pursuing/Passed/Dream) on an
    /// existing favorite and returns the updated row. Auto-creates the
    /// favorite (and the auto-watch alert) if one doesn't exist.
    /// </summary>
    Task<UserFavorite?> UpdateFavoriteStatusAsync(int boatListingId, string userId, InterestStatus status, CancellationToken ct = default);

    /// <summary>
    /// Creates FavoritePriceDrop watch alerts for every existing favorite the
    /// user has that isn't already being watched. Used when the user toggles
    /// AutoWatchFavorites ON so their library retroactively becomes a
    /// watch-list. Returns the number of alerts created.
    /// </summary>
    Task<int> BackfillAutoWatchAlertsAsync(string aspNetUserId, CancellationToken ct = default);
}
