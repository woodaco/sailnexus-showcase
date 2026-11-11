using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Data;
using SailNexus.Models.Common;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;

namespace SailNexus.Repositories.Concrete;

public class UserPreferencesRepository : GenericRepository<UserPreferences>, IUserPreferencesRepository
{
    private readonly IUserService _userService;
    private readonly ILogger<UserPreferencesRepository> _logger;

    public UserPreferencesRepository(
        SailboatNexusContext context,
        IUserService userService,
        ILogger<UserPreferencesRepository> logger) : base(context)
    {
        _userService = userService;
        _logger = logger;
    }

    public async Task<UserPreferences?> GetByUserIdAsync(string aspNetUserId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return null;
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var userId = await _userService.GetUserIdAsync(aspNetUserId);
            return await GetByUserIdAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load preferences for AspNetUserId {AspNetUserId}", aspNetUserId);
            return null;
        }
    }

    // Internal method for int UserId (used when we already have the converted ID)
    private async Task<UserPreferences?> GetByUserIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task<UserPreferences> CreateOrUpdateUserPreferencesAsync(UserPreferences preferences)
    {
        var existing = await GetByUserIdAsync(preferences.UserId);
        if (existing == null)
        {
            return await AddAsync(preferences);
        }
        else
        {
            existing.EmailNotifications = preferences.EmailNotifications;
            existing.SmsNotifications = preferences.SmsNotifications;
            existing.PushNotifications = preferences.PushNotifications;
            existing.DefaultSearchRadius = preferences.DefaultSearchRadius;
            existing.PreferredCurrency = preferences.PreferredCurrency;
            existing.PreferredLanguage = preferences.PreferredLanguage;
            existing.TimeZone = preferences.TimeZone;
            existing.Theme = preferences.Theme;
            existing.AutoSaveSearches = preferences.AutoSaveSearches;
            existing.ShowAdvancedFilters = preferences.ShowAdvancedFilters;

            return await UpdateAsync(existing);
        }
    }
}
