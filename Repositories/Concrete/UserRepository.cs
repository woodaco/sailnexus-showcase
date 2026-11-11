using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;

namespace SailNexus.Repositories.Concrete;

public class UserRepository : IUserRepository
{
    private readonly IdentityContext _identityContext;
    private readonly SailboatNexusContext _mainContext;
    private readonly IUserService _userService;
    private readonly DbSet<ApplicationUser> _dbSet;

    public UserRepository(IdentityContext identityContext, SailboatNexusContext mainContext, IUserService userService)
    {
        _identityContext = identityContext;
        _mainContext = mainContext;
        _userService = userService;
        _dbSet = identityContext.Set<ApplicationUser>();
    }

    // Basic CRUD operations from IGenericStringRepository
    public async Task<ApplicationUser?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FindAsync(id, cancellationToken);
    }

    public async Task<List<ApplicationUser>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.ToListAsync(cancellationToken);
    }

    public async Task<ApplicationUser> CreateAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        user.Id = Guid.NewGuid().ToString();
        _dbSet.Add(user);
        await _identityContext.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task<ApplicationUser> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        _dbSet.Update(user);
        await _identityContext.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var user = await GetByIdAsync(id);
        if (user != null)
        {
            _dbSet.Remove(user);
            await _identityContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        return false;
    }


    // Specialized user lookup methods
    public async Task<ApplicationUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _dbSet.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
    }

    // W2-2: GetUserByRefreshTokenAsync removed — refresh tokens migrated
    // to RefreshTokenRecords (hashed). Lookup happens through
    // IRefreshTokenStore.RotateAsync which returns the AspNetUserId; the
    // caller then loads the user via UserManager.FindByIdAsync.

    // User preferences and favorites methods (cross-context operations)
    public async Task<UserPreferences?> GetUserPreferencesAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        return await _mainContext.UserPreferences.SingleOrDefaultAsync(up => up.UserId == userId, cancellationToken);
    }

    public async Task<List<UserFavorite>> GetUserFavoritesAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        return await _mainContext.UserFavorites
            .Where(uf => uf.UserId == userId)
            .Include(uf => uf.BoatListing)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ApplicationUser>> GetUsersWhoFavoritedBoatAsync(int boatId, CancellationToken cancellationToken = default)
    {
        // Get int UserIds from favorites
        var intUserIds = await _mainContext.UserFavorites
            .Where(uf => uf.BoatListingId == boatId)
            .Select(uf => uf.UserId)
            .ToListAsync(cancellationToken);

        // Get AspNetUserIds from User table to match with ApplicationUsers
        var aspNetUserIds = await _mainContext.Users
            .Where(u => intUserIds.Contains(u.Id))
            .Select(u => u.AspNetUserId)
            .ToListAsync(cancellationToken);

        return await _dbSet
            .Where(u => aspNetUserIds.Contains(u.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserPreferences> UpdateUserPreferencesAsync(UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        var existing = await _mainContext.UserPreferences
            .FirstOrDefaultAsync(p => p.UserId == preferences.UserId, cancellationToken);

        if (existing == null)
        {
            _mainContext.UserPreferences.Add(preferences);
        }
        else
        {
            existing.MinPrice = preferences.MinPrice;
            existing.MaxPrice = preferences.MaxPrice;
            existing.MinLength = preferences.MinLength;
            existing.MaxLength = preferences.MaxLength;
            existing.PreferredMakes = preferences.PreferredMakes;
        }

        await _mainContext.SaveChangesAsync(cancellationToken);
        return existing ?? preferences;
    }

    public async Task<UserPreferences> UpdateUserPreferencesAsync(string aspNetUserId, UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        preferences.UserId = userId;
        return await UpdateUserPreferencesAsync(preferences);
    }

    // Favorites management methods
    public async Task<UserFavorite?> GetFavoriteAsync(string aspNetUserId, int boatListingId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        return await _mainContext.UserFavorites
            .FirstOrDefaultAsync(f => f.UserId == userId && f.BoatListingId == boatListingId, cancellationToken);
    }

    public async Task<UserFavorite> AddFavoriteAsync(UserFavorite favorite, CancellationToken cancellationToken = default)
    {
        _mainContext.UserFavorites.Add(favorite);
        await _mainContext.SaveChangesAsync(cancellationToken);
        return favorite;
    }

    public async Task RemoveFavoriteAsync(UserFavorite favorite, CancellationToken cancellationToken = default)
    {
        _mainContext.UserFavorites.Remove(favorite);
        await _mainContext.SaveChangesAsync(cancellationToken);
    }
}
