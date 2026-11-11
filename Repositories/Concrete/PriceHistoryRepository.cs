using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository for managing price history
/// </summary>
public class PriceHistoryRepository : GenericRepository<PriceHistory>, IPriceHistoryRepository
{
    private readonly ILogger<PriceHistoryRepository> _logger;

    public PriceHistoryRepository(SailboatNexusContext context, ILogger<PriceHistoryRepository> logger)
        : base(context)
    {
        _logger = logger;
    }

    /// <summary>
    /// Override AddAsync to set timestamp
    /// </summary>
    public override async Task<PriceHistory> AddAsync(PriceHistory priceHistory, CancellationToken cancellationToken = default)
    {
        priceHistory.RecordedDate = DateTime.UtcNow;

        var result = await base.AddAsync(priceHistory, cancellationToken);

        _logger.LogDebug("Created price history entry for listing {ListingId}: {Price}",
            priceHistory.BoatListingId, priceHistory.Price);

        return result;
    }

    public async Task<PriceHistory?> GetLatestPriceAsync(int listingId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(ph => ph.BoatListingId == listingId)
            .OrderByDescending(ph => ph.RecordedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<PriceHistory>> GetPriceChangesAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(ph => ph.BoatListing)
            .Where(ph => ph.RecordedDate >= startDate && ph.RecordedDate <= endDate)
            .OrderByDescending(ph => ph.RecordedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PriceHistory>> GetPriceDropsAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);

        return await _dbSet
            .Include(ph => ph.BoatListing)
            .Where(ph => ph.RecordedDate >= cutoffDate)
            .GroupBy(ph => ph.BoatListingId)
            .SelectMany(g => g.OrderBy(ph => ph.RecordedDate)
                .Zip(g.OrderBy(ph => ph.RecordedDate).Skip(1), (prev, curr) => new { prev, curr })
                .Where(pair => pair.curr.Price < pair.prev.Price)
                .Select(pair => pair.curr))
            .OrderByDescending(ph => ph.RecordedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> GetAveragePriceAsync(string make, string model, int? year = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(ph => ph.BoatListing)
            .Where(ph => ph.BoatListing.Make == make && ph.BoatListing.Model == model);

        if (year.HasValue)
            query = query.Where(ph => ph.BoatListing.Year == year.Value);

        var prices = await query.Select(ph => ph.Price).ToListAsync(cancellationToken);

        return prices.Any() ? prices.Average() : 0;
    }

    public async Task DeleteOldEntriesAsync(DateTime cutoffDate, CancellationToken cancellationToken = default)
    {
        var oldEntries = await _dbSet
            .Where(ph => ph.RecordedDate < cutoffDate)
            .ToListAsync(cancellationToken);

        if (oldEntries.Any())
        {
            await DeleteRangeAsync(oldEntries);

            _logger.LogInformation("Deleted {Count} old price history entries", oldEntries.Count);
        }
    }

    public async Task<List<PriceHistory>> GetByBoatIdAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(ph => ph.BoatListingId == boatId)
            .OrderByDescending(ph => ph.RecordedDate)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Helper method to delete price history by ID
    /// </summary>
    public async Task<bool> DeleteByIdHelperAsync(int id)
    {
        var priceHistory = await GetByIdAsync(id);
        if (priceHistory == null) return false;

        await base.DeleteAsync(priceHistory);
        return true;
    }

    /// <summary>
    /// Get all price changes for a boat after a specific date
    /// </summary>
    public async Task<List<PriceHistory>> GetPriceChangesAfterDateAsync(int boatId, DateTime afterDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(ph => ph.BoatListingId == boatId && ph.RecordedDate > afterDate)
            .OrderByDescending(ph => ph.RecordedDate)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get the most recent price record before a specific date
    /// </summary>
    public async Task<PriceHistory?> GetMostRecentPriceBeforeDateAsync(int boatId, DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(ph => ph.BoatListingId == boatId && ph.RecordedDate < beforeDate)
            .OrderByDescending(ph => ph.RecordedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Get all boats that had price changes since a specific date, including old and new prices.
    /// This identifies price drops by comparing consecutive price records.
    /// </summary>
    public async Task<List<PriceChangeInfo>> GetBoatsWithPriceChangesSinceAsync(DateTime sinceDate, CancellationToken cancellationToken = default)
    {
        // Get all price history records since the specified date
        var recentPrices = await _dbSet
            .Include(ph => ph.BoatListing)
            .Where(ph => ph.RecordedDate >= sinceDate)
            .OrderBy(ph => ph.BoatListingId)
            .ThenByDescending(ph => ph.RecordedDate)
            .ToListAsync(cancellationToken);

        if (!recentPrices.Any())
            return new List<PriceChangeInfo>();

        var priceChanges = new List<PriceChangeInfo>();
        var boatIds = recentPrices.Select(p => p.BoatListingId).Distinct().ToList();

        foreach (var boatId in boatIds)
        {
            // Get the most recent price for this boat (from the new records)
            var latestPrice = recentPrices
                .Where(p => p.BoatListingId == boatId)
                .OrderByDescending(p => p.RecordedDate)
                .FirstOrDefault();

            if (latestPrice == null) continue;

            // Get the previous price (the one just before our since date)
            var previousPrice = await GetMostRecentPriceBeforeDateAsync(boatId, sinceDate);

            if (previousPrice != null && previousPrice.Price != latestPrice.Price)
            {
                priceChanges.Add(new PriceChangeInfo
                {
                    BoatListingId = boatId,
                    OldPrice = previousPrice.Price,
                    NewPrice = latestPrice.Price,
                    ChangedAt = latestPrice.RecordedDate,
                    BoatListing = latestPrice.BoatListing
                });
            }
        }

        // Filter to only price drops (where new price is lower than old price)
        return priceChanges.Where(pc => pc.NewPrice < pc.OldPrice).ToList();
    }
}
