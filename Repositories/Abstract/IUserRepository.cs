using SailNexus.Models.Auth;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

public interface IUserRepository
{
    // Basic CRUD operations
    Task<ApplicationUser?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<List<ApplicationUser>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ApplicationUser> CreateAsync(ApplicationUser user, CancellationToken cancellationToken = default);
    Task<ApplicationUser> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);

    // Specialized user lookup methods
    Task<ApplicationUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    // W2-2: GetUserByRefreshTokenAsync removed; use IRefreshTokenStore.

    // User preferences and favorites methods (cross-context operations)
    Task<UserPreferences?> GetUserPreferencesAsync(string userId, CancellationToken cancellationToken = default);
    Task<List<UserFavorite>> GetUserFavoritesAsync(string userId, CancellationToken cancellationToken = default);
    Task<List<ApplicationUser>> GetUsersWhoFavoritedBoatAsync(int boatId, CancellationToken cancellationToken = default);
    Task<UserPreferences> UpdateUserPreferencesAsync(UserPreferences preferences, CancellationToken cancellationToken = default);
    Task<UserPreferences> UpdateUserPreferencesAsync(string userId, UserPreferences preferences, CancellationToken cancellationToken = default);

    // Favorites management
    Task<UserFavorite?> GetFavoriteAsync(string userId, int boatListingId, CancellationToken cancellationToken = default);
    Task<UserFavorite> AddFavoriteAsync(UserFavorite favorite, CancellationToken cancellationToken = default);
    Task RemoveFavoriteAsync(UserFavorite favorite, CancellationToken cancellationToken = default);
}
