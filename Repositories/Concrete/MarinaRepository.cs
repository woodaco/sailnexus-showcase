using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing marina entities and their specialized operations
/// </summary>
public class MarinaRepository : GenericRepository<Marina>, IMarinaRepository
{
    public MarinaRepository(SailboatNexusContext context) : base(context)
    {
    }

    // MARINA-SPECIFIC OPERATIONS

    public async Task<Marina?> GetByNameAndLocationAsync(string name, string city, string state, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .FirstOrDefaultAsync(m => m.Name == name && m.City == city && m.State == state, cancellationToken);
    }

    public async Task<List<Marina>> GetByRegionAsync(int regionId, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => m.GeographicRegionId == regionId)
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Marina>> GetMarinasWithinRadiusAsync(decimal latitude, decimal longitude, double radiusKm, CancellationToken cancellationToken = default)
    {
        // Using Haversine formula for distance calculation in SQL
        var sql = @"
            SELECT m.*, 
                   (6371 * ACOS(
                       COS(RADIANS(@lat)) * 
                       COS(RADIANS(m.Latitude)) * 
                       COS(RADIANS(m.Longitude) - RADIANS(@lon)) + 
                       SIN(RADIANS(@lat)) * 
                       SIN(RADIANS(m.Latitude))
                   )) AS Distance
            FROM Marinas m
            WHERE (6371 * ACOS(
                       COS(RADIANS(@lat)) * 
                       COS(RADIANS(m.Latitude)) * 
                       COS(RADIANS(m.Longitude) - RADIANS(@lon)) + 
                       SIN(RADIANS(@lat)) * 
                       SIN(RADIANS(m.Latitude))
                   )) <= @radius
            ORDER BY Distance";

        var marinas = await _context.Marinas
            .FromSqlRaw(
                sql,
                new SqlParameter("@lat", latitude),
                new SqlParameter("@lon", longitude),
                new SqlParameter("@radius", radiusKm))
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .ToListAsync(cancellationToken);

        return marinas;
    }

    public async Task<List<Marina>> GetByCityAsync(string city, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => m.City == city)
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Marina>> GetByStateAsync(string state, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => m.State == state)
            .OrderBy(m => m.City)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Marina>> GetByCountryAsync(string country, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => m.Country == country)
            .OrderBy(m => m.State)
            .ThenBy(m => m.City)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Marina>> GetMarinasWithActiveListingsAsync(int minListings = 1, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => m.Listings.Count(l => l.IsActive) >= minListings)
            .OrderByDescending(m => m.Listings.Count(l => l.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<MarinaStats> GetMarinaStatsAsync(int marinaId, CancellationToken cancellationToken = default)
    {
        var marina = await _dbSet
            .Include(m => m.Listings)
            .FirstOrDefaultAsync(m => m.Id == marinaId, cancellationToken);

        if (marina == null)
        {
            return new MarinaStats { MarinaId = marinaId };
        }

        var activeListings = marina.Listings.Where(l => l.IsActive).ToList();
        var allListings = marina.Listings.ToList();

        return new MarinaStats
        {
            MarinaId = marinaId,
            MarinaName = marina.Name,
            ActiveListingsCount = activeListings.Count,
            TotalListingsCount = allListings.Count,
            AverageListingPrice = activeListings.Any() ? activeListings.Average(l => l.Price) : null,
            MedianListingPrice = activeListings.Any() ? GetMedian(activeListings.Select(l => l.Price).OrderBy(p => p).ToList()) : null,
            MinListingPrice = activeListings.Any() ? activeListings.Min(l => l.Price) : null,
            MaxListingPrice = activeListings.Any() ? activeListings.Max(l => l.Price) : null,
            AverageBoatLength = activeListings.Any() ? activeListings.Average(l => l.LengthOverall) : null,
            UniqueBoatMakes = activeListings.Select(l => l.Make).Distinct().Count()
        };
    }

    public async Task<List<Marina>> SearchMarinasAsync(string searchTerm, int limit = 50, CancellationToken cancellationToken = default)
    {
        var term = searchTerm.ToLower();

        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m =>
                m.Name.ToLower().Contains(term) ||
                (m.City != null && m.City.ToLower().Contains(term)) ||
                (m.State != null && m.State.ToLower().Contains(term)) ||
                (m.Country != null && m.Country.ToLower().Contains(term)))
            .OrderBy(m => m.Name)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarinaWithDistance>> GetNearestMarinasAsync(decimal latitude, decimal longitude, int limit = 20, CancellationToken cancellationToken = default)
    {
        // Using raw SQL for distance calculation and sorting
        var sql = @"
            SELECT m.Id, m.Name, m.City, m.State, m.Country, m.Latitude, m.Longitude,
                   (6371 * ACOS(
                       COS(RADIANS(@lat)) * 
                       COS(RADIANS(m.Latitude)) * 
                       COS(RADIANS(m.Longitude) - RADIANS(@lon)) + 
                       SIN(RADIANS(@lat)) * 
                       SIN(RADIANS(m.Latitude))
                   )) AS Distance
            FROM Marinas m
            ORDER BY Distance
            OFFSET 0 ROWS FETCH NEXT @limit ROWS ONLY";

        var results = await _context.Database
            .SqlQueryRaw<MarinaDistanceResult>(
                sql,
                new SqlParameter("@lat", latitude),
                new SqlParameter("@lon", longitude),
                new SqlParameter("@limit", limit))
            .ToListAsync(cancellationToken);

        var marinaIds = results.Select(r => r.Id).ToList();
        var marinas = await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .Where(m => marinaIds.Contains(m.Id))
            .ToListAsync(cancellationToken);

        return results.Select(r => new MarinaWithDistance
        {
            Marina = marinas.First(m => m.Id == r.Id),
            DistanceKm = (decimal)r.Distance
        }).ToList();
    }

    public async Task<List<Marina>> GetPopularMarinasAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(m => m.GeographicRegion)
            .Include(m => m.Listings.Where(l => l.IsActive))
            .OrderByDescending(m => m.Listings.Count(l => l.IsActive))
            .ThenByDescending(m => m.Listings.Count)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    // HELPER METHODS

    private static decimal GetMedian(List<decimal> values)
    {
        if (!values.Any()) return 0;

        var count = values.Count;
        if (count % 2 == 0)
        {
            return (values[count / 2 - 1] + values[count / 2]) / 2;
        }
        return values[count / 2];
    }
}

/// <summary>
/// Helper class for distance calculation results
/// </summary>
public class MarinaDistanceResult
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public double Distance { get; set; }
}
