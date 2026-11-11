using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Location;
using SailNexus.Services.Search;

namespace SailNexus.Repositories.Concrete;

public partial class DashboardRepository
{

    public async Task<List<UserFavorite>> GetRecentFavoritesAsync(string userId, int count, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new List<UserFavorite>();
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);

            return await _context.UserFavorites
                .AsNoTracking()
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.Images)
                .Include(f => f.BoatListing)
                .ThenInclude(b => b!.Marina)
                .Where(f => f.UserId == internalUserId)
                .OrderByDescending(f => f.CreatedDate)
                .Take(count)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load recent favorites for user {UserId}", userId);
            return new List<UserFavorite>();
        }
    }

    // SAVED SEARCHES

    public async Task<List<SavedSearch>> GetSavedSearchesAsync(string userId, int count, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new List<SavedSearch>();
        }

        try
        {
            // Convert AspNetUserId to internal User.Id
            var internalUserId = await _userService.GetUserIdAsync(userId);

            return await _context.SavedSearches
                .AsNoTracking()
                .Where(s => s.UserId == internalUserId && s.IsActive)
                .OrderByDescending(s => s.LastRunDate)
                .Take(count)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load saved searches for user {UserId}", userId);
            return new List<SavedSearch>();
        }
    }

    // ALERT SUBSCRIPTIONS
    // Alert CRUD + surfacing now lives on AlertSubscriptionManager + the
    // /api/alert-subscriptions controller (see plan harmonic-singing-reef).
    // Callers that previously read price alerts from this repository should
    // move to the AlertSubscription endpoint directly.

    // USER ANALYTICS & ACTIVITY

    public async Task<List<SearchActivity>> GetSearchActivityAsync(string userId, int count, CancellationToken cancellationToken = default)
    {
        // SearchActivity.UserId is AspNetUserId (string), so use original userId
        // In a real application, this would be more complex.
        return await _context.SearchActivities
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.SearchDate)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<UserAnalytics> GetUserAnalyticsAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var internalUserId = await _userService.GetUserIdAsync(userId);

        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);

        var favoriteListings = await _context.UserFavorites
            .Where(f => f.UserId == internalUserId)
            .Join(_context.BoatListings,
                f => f.BoatListingId,
                s => s.Id,
                (f, s) => new { s.Price, s.LengthOverall, Make = s.Make ?? "Unknown" })
            .ToListAsync(cancellationToken);

        var averagePrice = favoriteListings.Any() ? favoriteListings.Average(l => l.Price) : 0m;
        var validLengths = favoriteListings.Where(l => l.LengthOverall > 0).ToList();
        var averageLength = validLengths.Any() ? (decimal)validLengths.Average(l => l.LengthOverall!.Value) : 0m;
        var favoriteMakes = favoriteListings
            .GroupBy(l => l.Make)
            .ToDictionary(g => g.Key, g => g.Count());

        return new UserAnalytics
        {
            TotalFavorites = favoriteListings.Count,
            TotalSavedSearches = await _context.SavedSearches.CountAsync(s => s.UserId == internalUserId && s.IsActive, cancellationToken),
            TotalPriceAlerts = await _context.AlertSubscriptions
                .Where(a => a.UserId == internalUserId
                    && a.IsActive
                    && (a.PausedUntil == null || a.PausedUntil <= DateTime.UtcNow))
                .CountAsync(cancellationToken),
            AverageFavoritePrice = averagePrice,
            AverageFavoriteLength = averageLength,
            FavoriteMakes = favoriteMakes,
            RecentActivity = new List<string>() // This was a private method in controller, will be handled in manager
        };
    }
}
