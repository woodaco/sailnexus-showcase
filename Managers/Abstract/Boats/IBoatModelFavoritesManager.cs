using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Favorite boat models (UserFavoriteBoats) + auto-created BoatWatch /
/// DreamBoatWatch subscriptions. Extracted from the IBoatsManager
/// god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatModelFavoritesManager
{
    Task AddToFavoritesAsync(int boatId, string userId, string? notes = null, CancellationToken ct = default);

    Task RemoveFromFavoritesAsync(int boatId, string userId, CancellationToken ct = default);

    Task<PagedResult<FavoriteBoatModelDto>> GetFavoriteBoatsAsync(string userId, int page = 1, int pageSize = 20, CancellationToken ct = default);
}
