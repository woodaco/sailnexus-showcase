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

    public async Task<List<UserFavorite>> GetUserFavoritesWithListingsAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var internalUserId = await _userService.GetUserIdAsync(userId);

        return await _context.UserFavorites
            .AsNoTracking()
            .Include(f => f.BoatListing)
            .Where(f => f.UserId == internalUserId)
            .ToListAsync(cancellationToken);
    }

    // RECOMMENDATIONS & MARKET DATA

    public async Task<List<BoatListing>> GetBoatListingsForRecommendationsAsync(Models.Common.UserPreferences preferences, string userId, CancellationToken cancellationToken = default)
    {
        // Convert AspNetUserId to internal User.Id
        var internalUserId = await _userService.GetUserIdAsync(userId);

        var query = _context.BoatListings
            .Include(b => b.Images)
            .Include(b => b.BlueWaterRating)
            .Where(b => b.IsActive &&
                        !_context.UserFavorites.Any(f => f.UserId == internalUserId && f.BoatListingId == b.Id))
            .Where(b => preferences.PreferredMakes.Contains(b.Make!) ||
                        (b.Price >= preferences.MinPrice && b.Price <= preferences.MaxPrice) ||
                        (b.LengthOverall >= preferences.MinLength && b.LengthOverall <= preferences.MaxLength))
            .OrderByDescending(b => b.BlueWaterRating != null ? b.BlueWaterRating.OverallScore : 0)
            .Take(10)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        return await query;
    }

    public async Task<List<BoatListing>> GetGeneralSailboatRecommendationsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .AsNoTracking()
            .Include(b => b.Images)
            .Include(b => b.BlueWaterRating)
            .Where(b => b.IsActive && b.BlueWaterRating != null && b.BlueWaterRating.OverallScore > 7)
            .OrderByDescending(b => b.BlueWaterRating!.OverallScore)
            .Take(10)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PriceHistory>> GetRecentPriceChangesAsync(Models.Common.UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        return await _context.PriceHistories
            .Include(p => p.BoatListing)
            .Where(p => p.RecordedDate > DateTime.UtcNow.AddDays(-7) &&
                        preferences.PreferredMakes.Contains(p.BoatListing!.Make!) &&
                        p.Notes!.Contains("reduced", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.RecordedDate)
            .Take(5)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<BoatListing>> GetBoatListingsForMarketAnalysisAsync(Models.Common.UserPreferences preferences, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(b => b.IsActive &&
                        (preferences.PreferredMakes.Count == 0 || preferences.PreferredMakes.Contains(b.Make!)) &&
                        b.Price >= preferences.MinPrice && b.Price <= preferences.MaxPrice)
            .Include(b => b.PriceHistories)
            .ToListAsync(cancellationToken);
    }
}
