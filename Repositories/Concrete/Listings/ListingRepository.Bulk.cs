using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.Catalog;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using SailNexus.Services.Listings;
using SailNexus.Utilities;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class ListingRepository
{

    public async Task<bool> ExistsAsync(string externalId, string source, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .AnyAsync(l => l.ExternalListingId == externalId && l.Source == source && !l.IsDeleted, cancellationToken);
    }

    public async Task<int> CountBySourceAsync(string source, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .CountAsync(l => l.Source == source && l.IsActive && !l.IsDeleted, cancellationToken);
    }

    public async Task<List<BoatListing>> GetRecentlyUpdatedAsync(int hours = 24, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddHours(-hours);
        return await _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.LastUpdatedDate >= cutoffDate && l.IsActive && !l.IsDeleted)
            .OrderByDescending(l => l.LastUpdatedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkInactiveAsync(List<string> activeExternalIds, string source, CancellationToken cancellationToken = default)
    {
        var listingsToDeactivate = await _dbSet
            .Where(l => l.Source == source &&
                        l.IsActive &&
                        !activeExternalIds.Contains(l.ExternalListingId) &&
                        !l.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var listing in listingsToDeactivate)
        {
            listing.IsActive = false;
            listing.LastUpdatedDate = DateTime.UtcNow;

            // V2 alert pipeline: emit ListingRemoved per listing. This is
            // the dominant "boat disappeared from source" path — critical
            // for BoatWatch users whose boats get sold.
            _domainEvents.Stage(
                CatalogEventType.ListingRemoved,
                boatListingId: listing.Id,
                payloadJson: JsonSerializer.Serialize(new
                {
                    reason = "source_no_longer_lists",
                    source,
                    externalListingId = listing.ExternalListingId
                }));
        }

        if (listingsToDeactivate.Any())
        {
            await SaveChangesAsync();
            _outboxNotifier.KickDrain();
            _logger.LogInformation("Marked {Count} listings from {Source} as inactive", listingsToDeactivate.Count, source);

            await EnqueueFixtureInvalidationsAsync(
                listingsToDeactivate.Select(l => l.Id),
                "source_no_longer_lists");
        }
    }

    // Discovery methods - filter listings by boat model
    public async Task<List<BoatListing>> GetByBoatIdAsync(int boatId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .Include(l => l.BlueWaterRating)
            .Include(l => l.Boat) // Include the boat model information
            .AsSplitQuery()
            .Where(l => l.BoatId == boatId && l.IsActive && !l.IsDeleted)
            .PubliclyVisible() // S22 (FIND-085): public catalogue only
            .OrderByDescending(l => l.LastUpdatedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<BoatListing>> GetByBoatIdAsync(int boatId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .Include(l => l.BlueWaterRating)
            .Include(l => l.Boat) // Include the boat model information
            .AsSplitQuery()
            .Where(l => l.BoatId == boatId && l.IsActive && !l.IsDeleted)
            .PubliclyVisible(); // S22 (FIND-085): public catalogue only

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(l => l.LastUpdatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<BoatListing>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };
    }

    public async Task<PagedResult<BoatListing>> SearchByMakeModelAsync(
        string make,
        string model,
        int page,
        int pageSize,
        bool includeFuzzy = true, CancellationToken cancellationToken = default)
    {
        var normalizedMake = make.Trim().ToLower();
        var normalizedModel = model.Trim().ToLower();

        _logger.LogDebug("SearchByMakeModelAsync: make={Make}, model={Model}, fuzzy={Fuzzy}",
            normalizedMake, normalizedModel, includeFuzzy);

        var query = _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .Include(l => l.BlueWaterRating)
            .Include(l => l.Boat)
            .AsSplitQuery()
            .Where(l => l.IsActive && !l.IsDeleted);

        if (includeFuzzy)
        {
            // Match by: linked Boat model OR listing's own Make+Model text fields
            query = query.Where(l =>
                // Match via linked Boat entity (exact match on normalized values)
                (l.Boat != null &&
                 l.Boat.Make != null && l.Boat.Model != null &&
                 l.Boat.Make.ToLower() == normalizedMake &&
                 l.Boat.Model.ToLower() == normalizedModel) ||
                // Or match via listing's own text fields (contains/fuzzy match)
                (l.Make != null && l.Model != null &&
                 l.Make.ToLower().Contains(normalizedMake) &&
                 l.Model.ToLower().Contains(normalizedModel))
            );
        }
        else
        {
            // Exact match on linked boat only
            query = query.Where(l =>
                l.Boat != null &&
                l.Boat.Make != null && l.Boat.Model != null &&
                l.Boat.Make.ToLower() == normalizedMake &&
                l.Boat.Model.ToLower() == normalizedModel
            );
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(l => l.LastUpdatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        _logger.LogDebug("SearchByMakeModelAsync found {Count} listings for {Make} {Model}",
            totalCount, make, model);

        return new PagedResult<BoatListing>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        };
    }

    // Geospatial methods
    public async Task<List<BoatListing>> GetListingsInBoundsAsync(decimal southLat, decimal northLat, decimal westLon, decimal eastLon, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted &&
                       l.Latitude.HasValue && l.Longitude.HasValue &&
                       l.Latitude >= southLat && l.Latitude <= northLat &&
                       l.Longitude >= westLon && l.Longitude <= eastLon)
            .PubliclyVisible() // S22 (FIND-085): public catalogue only
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .ToListAsync(cancellationToken);
    }

    // Admin/Analytics methods
    public override async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .CountAsync(l => !l.IsDeleted, cancellationToken);
    }

    public async Task<int> CountActiveAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .CountAsync(l => l.IsActive && !l.IsDeleted, cancellationToken);
    }

    public async Task<int> CountCreatedSinceAsync(DateTime since, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .CountAsync(l => l.FirstSeenDate >= since && !l.IsDeleted, cancellationToken);
    }

    public async Task<decimal?> GetAveragePriceAsync(CancellationToken cancellationToken = default)
    {
        var activeListings = _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0);

        if (await activeListings.AnyAsync(cancellationToken))
        {
            return await activeListings.AverageAsync(l => l.Price, cancellationToken);
        }

        return null;
    }

    public async Task<decimal?> GetMedianPriceAsync(CancellationToken cancellationToken = default)
    {
        var prices = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0)
            .Select(l => l.Price)
            .OrderBy(p => p)
            .ToListAsync(cancellationToken);

        if (prices.Count == 0)
        {
            return null;
        }

        var mid = prices.Count / 2;
        return prices.Count % 2 == 0
            ? (prices[mid - 1] + prices[mid]) / 2m
            : prices[mid];
    }

    public async Task<BoatListing?> GetNewestAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => !l.IsDeleted)
            .OrderByDescending(l => l.FirstSeenDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<(string Make, int Count, decimal AvgPrice)>> GetTopMakesAsync(int take = 5, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && !string.IsNullOrEmpty(l.Make) && l.Price > 0)
            .GroupBy(l => l.Make)
            .Select(g => new
            {
                Make = g.Key,
                Count = g.Count(),
                AvgPrice = g.Average(x => x.Price)
            })
            .OrderByDescending(x => x.Count)
            .Take(take)
            .Select(x => ValueTuple.Create(x.Make!, x.Count, x.AvgPrice))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<(string Range, int Count, decimal Percentage)>> GetPriceDistributionAsync(CancellationToken cancellationToken = default)
    {
        var totalActiveListings = await _dbSet
            .CountAsync(l => l.IsActive && !l.IsDeleted && l.Price > 0, cancellationToken);

        if (totalActiveListings == 0)
            return new List<(string, int, decimal)>();

        // Single grouped query instead of 5 separate COUNT queries
        var distribution = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0)
            .GroupBy(l =>
                l.Price < 50000 ? "Under $50K" :
                l.Price < 100000 ? "$50K - $100K" :
                l.Price < 200000 ? "$100K - $200K" :
                l.Price < 500000 ? "$200K - $500K" : "$500K+")
            .Select(g => new { Range = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Build results in the expected order, defaulting to 0 for missing ranges
        var rangeOrder = new[] { "Under $50K", "$50K - $100K", "$100K - $200K", "$200K - $500K", "$500K+" };
        var countsByRange = distribution.ToDictionary(d => d.Range, d => d.Count);

        var results = new List<(string Range, int Count, decimal Percentage)>();
        foreach (var rangeName in rangeOrder)
        {
            var count = countsByRange.GetValueOrDefault(rangeName, 0);
            var percentage = (decimal)count / totalActiveListings * 100;
            results.Add((rangeName, count, Math.Round(percentage, 1)));
        }

        return results;
    }

    public async Task<List<(string Region, int Count, decimal AvgPrice)>> GetRegionDistributionAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && !string.IsNullOrEmpty(l.State) && l.Price > 0)
            .GroupBy(l => l.State)
            .Select(g => new
            {
                Region = g.Key,
                Count = g.Count(),
                AvgPrice = g.Average(x => x.Price)
            })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .Select(x => ValueTuple.Create(x.Region!, x.Count, x.AvgPrice))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<(string Month, decimal AvgPrice, int Count)>> GetPriceHistoryAsync(int months = 6, CancellationToken cancellationToken = default)
    {
        var startDate = DateTime.UtcNow.AddMonths(-months);

        // First get the grouped data without string formatting (EF Core friendly)
        var groupedData = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.FirstSeenDate >= startDate && l.Price > 0)
            .GroupBy(l => new { Year = l.FirstSeenDate.Year, Month = l.FirstSeenDate.Month })
            .Select(g => new
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                AvgPrice = g.Average(x => x.Price),
                Count = g.Count()
            })
            .OrderBy(x => x.Year).ThenBy(x => x.Month)
            .ToListAsync(cancellationToken);

        // Format the month strings in C# after database query
        return groupedData
            .Select(x => ($"{x.Year}-{x.Month:D2}", x.AvgPrice, x.Count))
            .ToList();
    }

    public async Task<int> GetAverageDaysOnMarketAsync(CancellationToken cancellationToken = default)
    {
        // Use EF.Functions.DateDiffDay to compute the average entirely on the database server
        // instead of loading all rows into memory
        var avgDays = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted)
            .Select(l => (double?)EF.Functions.DateDiffDay(l.FirstSeenDate, DateTime.UtcNow))
            .AverageAsync(cancellationToken);

        return avgDays.HasValue ? (int)avgDays.Value : 0;
    }

    public async Task<decimal> GetPriceChangePercentageAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);

        var currentAvgPrice = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0)
            .AverageAsync(l => (double?)l.Price, cancellationToken) ?? 0;

        var pastAvgPrice = await _dbSet
            .Where(l => l.IsActive && !l.IsDeleted && l.FirstSeenDate <= cutoffDate && l.Price > 0)
            .AverageAsync(l => (double?)l.Price, cancellationToken) ?? 0;

        if (pastAvgPrice == 0) return 0;

        return (decimal)(((currentAvgPrice - pastAvgPrice) / pastAvgPrice) * 100);
    }

    public async Task<(int Count, decimal Mean, decimal StdDev)> GetCohortPriceStatsAsync(
        string make, string model, int year, int yearTolerance = 2, int? excludeListingId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(make) || string.IsNullOrWhiteSpace(model))
        {
            return (0, 0m, 0m);
        }

        var lowYear = year - yearTolerance;
        var highYear = year + yearTolerance;

        var query = _dbSet
            .AsNoTracking()
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0)
            .Where(l => l.Year != null && l.Year >= lowYear && l.Year <= highYear)
            .Where(l => l.Make != null && l.Model != null
                        && EF.Functions.Like(l.Make, make)
                        && EF.Functions.Like(l.Model, model));

        if (excludeListingId is { } exId)
        {
            query = query.Where(l => l.Id != exId);
        }

        // Pull prices as doubles to compute stats client-side — the cohort
        // size is bounded (a few hundred at most) so this is cheap and keeps
        // the math exact regardless of provider stddev support.
        var prices = await query.Select(l => (double)l.Price).ToListAsync(cancellationToken);
        var count = prices.Count;
        if (count == 0)
        {
            return (0, 0m, 0m);
        }

        var mean = prices.Average();
        var variance = prices.Sum(p => (p - mean) * (p - mean)) / count;
        var stdDev = Math.Sqrt(variance);

        return (count, (decimal)mean, (decimal)stdDev);
    }
}
