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

    public async Task<Dictionary<string, object>> GetDashboardStatsAsync(CancellationToken cancellationToken = default)
    {
        var stats = new Dictionary<string, object>();

        var totalListings = await _context.BoatListings.CountAsync(s => s.IsActive, cancellationToken);
        var totalUsers = await _identityContext.Users.CountAsync(cancellationToken);
        var totalFavorites = await _context.UserFavorites.CountAsync(cancellationToken);
        var totalSavedSearches = await _context.SavedSearches.CountAsync(s => s.IsActive, cancellationToken);
        var averagePrice = await _context.BoatListings
            .Where(s => s.IsActive && s.Price > 0)
            .AverageAsync(s => (decimal?)s.Price, cancellationToken) ?? 0;

        var recentListingsCount = await _context.BoatListings
            .CountAsync(s => s.IsActive && s.FirstSeenDate > DateTime.UtcNow.AddDays(-7), cancellationToken);

        stats["TotalListings"] = totalListings;
        stats["TotalUsers"] = totalUsers;
        stats["TotalFavorites"] = totalFavorites;
        stats["TotalSavedSearches"] = totalSavedSearches;
        stats["AveragePrice"] = averagePrice;
        stats["RecentListings"] = recentListingsCount;

        return stats;
    }

    public async Task<List<BoatListing>> GetRecentListingsAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .AsNoTracking()
            .Include(s => s.Images.Where(i => i.IsPrimary))
            .Where(s => s.IsActive)
            .OrderByDescending(s => s.FirstSeenDate)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ScraperRun>> GetRecentScraperRunsAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        return await _context.ScraperRuns
            .Include(r => r.ScraperConfiguration)
            .OrderByDescending(r => r.StartTime)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetListingsBySourceAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(s => s.IsActive)
            .GroupBy(s => s.Source)
            .Select(g => new { Source = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Source ?? "Unknown", x => x.Count, cancellationToken);
    }

    public async Task<List<PriceHistory>> GetRecentPriceChangesAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        return await _context.PriceHistories
            .Include(p => p.BoatListing)
            .OrderByDescending(p => p.RecordedDate)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> GetAverageListingPriceAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(s => s.IsActive && s.Price > 0)
            .AverageAsync(s => (decimal?)s.Price, cancellationToken) ?? 0;
    }

    public async Task<int> GetTotalActiveListingsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .CountAsync(s => s.IsActive, cancellationToken);
    }

    public async Task<List<object>> GetMarketTrendsAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var startDate = DateTime.UtcNow.AddDays(-days);

        var trends = await _context.BoatListings
            .Where(s => s.IsActive && s.FirstSeenDate >= startDate)
            .GroupBy(s => s.FirstSeenDate.Date)
            .Select(g => new
            {
                Date = g.Key,
                Count = g.Count(),
                AveragePrice = g.Average(s => s.Price)
            })
            .OrderBy(g => g.Date)
            .Cast<object>()
            .ToListAsync(cancellationToken);

        return trends;
    }

}
