using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing boat models (specifications/designs)
/// Inherits from GenericRepository for common CRUD operations and adds boat-specific functionality
/// </summary>
public class BoatRepository : GenericRepository<Boat>, IBoatRepository
{
    public BoatRepository(SailboatNexusContext context) : base(context)
    {
    }

    // OVERRIDES - Base queryable without eager loading

    /// <summary>
    /// Returns a base queryable WITHOUT eager-loaded Images.
    /// Callers that need images should chain .Include(b => b.Images) explicitly.
    /// </summary>
    public override IQueryable<Boat> GetQueryable()
    {
        return _dbSet.AsQueryable();
    }

    /// <summary>
    /// Returns a queryable with Images eagerly loaded for display scenarios.
    /// </summary>
    public IQueryable<Boat> GetQueryableWithImages()
    {
        return _dbSet.Include(b => b.Images);
    }

    public override async Task<Boat?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public override async Task<List<Boat>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (!idList.Any())
            return new List<Boat>();

        return await _dbSet
            .Include(b => b.Images)
            .Where(b => idList.Contains(b.Id))
            .ToListAsync(cancellationToken);
    }

    // BOAT MODEL SPECIFIC METHODS

    public async Task<Boat?> GetByMakeAndModelAsync(string make, string model, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Include(b => b.Listings.Where(l => l.IsActive))
            .AsSplitQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Make == make && b.Model == model, cancellationToken);
    }

    public async Task<List<Boat>> GetByMakeAsync(string make, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.Make == make)
            .OrderBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public IQueryable<BoatListing> GetQueryableBoatListings()
    {
        return _context.BoatListings
            .Include(bl => bl.Boat)
            .Include(bl => bl.Images)
            .Include(bl => bl.BlueWaterRating)
            .Include(bl => bl.PriceHistories)
            .AsSplitQuery()
            .Where(bl => bl.IsActive);
    }

    public async Task<List<Boat>> GetByMakesAsync(IEnumerable<string> makes, CancellationToken cancellationToken = default)
    {
        var makesList = makes.ToList();
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => makesList.Contains(b.Make))
            .OrderBy(b => b.Make)
            .ThenBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> FindSimilarBoatsAsync(
        decimal? lengthOverall = null,
        decimal? displacement = null,
        decimal? sailArea = null,
        string? rigType = null,
        string? hullType = null,
        int maxResults = 50, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Include(b => b.Images).AsQueryable();

        // Build similarity scoring based on specifications
        if (lengthOverall.HasValue)
        {
            var lengthTolerance = lengthOverall.Value * 0.15m; // 15% tolerance
            query = query.Where(b => b.LengthOverall >= lengthOverall.Value - lengthTolerance &&
                                   b.LengthOverall <= lengthOverall.Value + lengthTolerance);
        }

        if (displacement.HasValue)
        {
            var displacementTolerance = displacement.Value * 0.25m; // 25% tolerance
            query = query.Where(b => b.Displacement >= displacement.Value - displacementTolerance &&
                                   b.Displacement <= displacement.Value + displacementTolerance);
        }

        if (sailArea.HasValue)
        {
            var sailAreaTolerance = sailArea.Value * 0.20m; // 20% tolerance
            query = query.Where(b => b.SailAreaTotal >= sailArea.Value - sailAreaTolerance &&
                                   b.SailAreaTotal <= sailArea.Value + sailAreaTolerance);
        }

        if (!string.IsNullOrEmpty(rigType))
        {
            query = query.Where(b => b.RigType == rigType);
        }

        if (!string.IsNullOrEmpty(hullType))
        {
            query = query.Where(b => b.HullType == hullType);
        }

        // Order by data quality score to get the best matches first
        return await query
            .OrderByDescending(b => b.DataQualityScore)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .Take(maxResults)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetByBoatTypeAsync(string boatType, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.BoatType == boatType)
            .OrderBy(b => b.Make)
            .ThenBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetByLengthRangeAsync(decimal minLength, decimal maxLength, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.LengthOverall >= minLength && b.LengthOverall <= maxLength)
            .OrderBy(b => b.LengthOverall)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetByDesignerAsync(string designer, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.Designer == designer)
            .OrderBy(b => b.YearIntroduced)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetByBuilderAsync(string builder, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.Builder == builder)
            .OrderBy(b => b.YearIntroduced)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetByYearRangeAsync(int? minYear = null, int? maxYear = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Include(b => b.Images).AsNoTracking().AsQueryable();

        if (minYear.HasValue)
        {
            query = query.Where(b => b.YearIntroduced >= minYear.Value);
        }

        if (maxYear.HasValue)
        {
            query = query.Where(b => b.YearIntroduced <= maxYear.Value || b.YearDiscontinued <= maxYear.Value);
        }

        return await query
            .OrderBy(b => b.YearIntroduced)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetPopularModelsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Include(b => b.Listings.Where(l => l.IsActive))
            .AsSplitQuery()
            .AsNoTracking()
            .OrderByDescending(b => b.Listings.Count(l => l.IsActive))
            .ThenByDescending(b => b.DataQualityScore)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetHighQualityModelsAsync(decimal minQualityScore = 0.8m, int limit = 100, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(b => b.Images)
            .Where(b => b.DataQualityScore >= minQualityScore)
            .OrderByDescending(b => b.DataQualityScore)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> SearchBoatModelsAsync(string searchTerm, int limit = 50, CancellationToken cancellationToken = default)
    {
        var term = searchTerm.ToLower();

        return await _dbSet
            .Include(b => b.Images)
            .Where(b =>
                b.Make.ToLower().Contains(term) ||
                b.Model.ToLower().Contains(term) ||
                (b.Designer != null && b.Designer.ToLower().Contains(term)) ||
                (b.Builder != null && b.Builder.ToLower().Contains(term)) ||
                (b.BoatType != null && b.BoatType.ToLower().Contains(term)) ||
                (b.RigType != null && b.RigType.ToLower().Contains(term)) ||
                (b.HullType != null && b.HullType.ToLower().Contains(term)))
            .OrderByDescending(b => b.DataQualityScore)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<BoatModelStats> GetBoatModelStatsAsync(int boatId, CancellationToken cancellationToken = default)
    {
        var boat = await _dbSet
            .FirstOrDefaultAsync(b => b.Id == boatId, cancellationToken);

        if (boat == null)
        {
            return new BoatModelStats { BoatId = boatId };
        }

        var listingsQuery = _context.Set<BoatListing>().Where(l => l.BoatId == boatId);

        var aggregates = await listingsQuery
            .GroupBy(l => 1)
            .Select(g => new
            {
                TotalCount = g.Count(),
                ActiveCount = g.Count(l => l.IsActive),
                AvgPrice = (decimal?)g.Where(l => l.IsActive).Average(l => l.Price),
                MinPrice = (decimal?)g.Where(l => l.IsActive).Min(l => l.Price),
                MaxPrice = (decimal?)g.Where(l => l.IsActive).Max(l => l.Price),
                AvgFirstSeenTicks = (double?)g.Where(l => l.IsActive).Average(l => EF.Functions.DateDiffDay(l.FirstSeenDate, DateTime.UtcNow)),
                LastListingDate = (DateTime?)g.Max(l => l.FirstSeenDate),
                FirstListingDate = (DateTime?)g.Min(l => l.FirstSeenDate)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var yearsWithListings = await listingsQuery
            .Where(l => l.Year.HasValue)
            .Select(l => l.Year!.Value)
            .Distinct()
            .OrderBy(y => y)
            .ToListAsync(cancellationToken);

        decimal? medianPrice = null;
        if (aggregates != null && aggregates.ActiveCount > 0)
        {
            var activePrices = await listingsQuery
                .Where(l => l.IsActive)
                .Select(l => l.Price)
                .OrderBy(p => p)
                .ToListAsync(cancellationToken);
            medianPrice = GetMedianPrice(activePrices);
        }

        return new BoatModelStats
        {
            BoatId = boatId,
            Make = boat.Make,
            Model = boat.Model,
            ActiveListingsCount = aggregates?.ActiveCount ?? 0,
            TotalListingsCount = aggregates?.TotalCount ?? 0,
            AverageListingPrice = aggregates?.AvgPrice,
            MedianListingPrice = medianPrice,
            MinListingPrice = aggregates?.MinPrice,
            MaxListingPrice = aggregates?.MaxPrice,
            AverageDaysOnMarket = aggregates?.AvgFirstSeenTicks != null ? (decimal)aggregates.AvgFirstSeenTicks : null,
            DataQualityScore = boat.DataQualityScore,
            LastListingDate = aggregates?.LastListingDate,
            FirstListingDate = aggregates?.FirstListingDate,
            YearsWithListings = yearsWithListings
        };
    }

    public async Task<List<string>> GetAllMakesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Select(b => b.Make)
            .Distinct()
            .OrderBy(make => make)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<string>> GetModelsByMakeAsync(string make, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(b => b.Make == make)
            .Select(b => b.Model)
            .Distinct()
            .OrderBy(model => model)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Boat>> GetModelsNeedingEnrichmentAsync(decimal maxQualityScore = 0.5m, int limit = 100, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(b => b.DataQualityScore <= maxQualityScore)
            .OrderBy(b => b.DataQualityScore)
            .ThenBy(b => b.Make)
            .ThenBy(b => b.Model)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    // HELPER METHODS

    private static decimal GetMedianPrice(List<decimal> prices)
    {
        if (!prices.Any()) return 0;

        var count = prices.Count;
        if (count % 2 == 0)
        {
            return (prices[count / 2 - 1] + prices[count / 2]) / 2;
        }
        return prices[count / 2];
    }
}
