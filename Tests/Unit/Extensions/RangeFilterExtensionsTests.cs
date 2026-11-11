using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Extensions;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Extensions;

public class RangeFilterExtensionsTests : IDisposable
{
    private readonly SailboatNexusContext _context;

    public RangeFilterExtensionsTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"range-{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        _context.BoatListings.AddRange(
            new BoatListing { Id = 1, Title = "A", Source = "test", SourceUrl = "u", Price = 50_000, Year = 1990, IsActive = true },
            new BoatListing { Id = 2, Title = "B", Source = "test", SourceUrl = "u", Price = 100_000, Year = 2000, IsActive = true },
            new BoatListing { Id = 3, Title = "C", Source = "test", SourceUrl = "u", Price = 200_000, Year = 2010, IsActive = true },
            new BoatListing { Id = 4, Title = "D", Source = "test", SourceUrl = "u", Price = 500_000, Year = 2020, IsActive = true });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private static string Ids(IEnumerable<BoatListing> rows) => string.Join(",", rows.Select(r => r.Id).OrderBy(i => i));

    [Fact]
    public void NullMinAndMax_ReturnsAllRows()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Price, (decimal?)null, (decimal?)null).ToList();
        Assert.True(result.Count == 4,
            $"WhereInRange with null min and null max must be a no-op and return all 4 seeded rows; got {result.Count} (ids=[{Ids(result)}])");
    }

    [Fact]
    public void MinOnly_FiltersBelowMin()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Price, (decimal?)100_000, (decimal?)null).ToList();
        Assert.True(result.Count == 3,
            $"Min=100_000 with null max must drop only the $50_000 row (id=1) and keep rows 2/3/4; got {result.Count} (ids=[{Ids(result)}])");
        Assert.DoesNotContain(result, r => r.Id == 1);
        Assert.All(result, r => Assert.True(r.Price >= 100_000m,
            $"Row id={r.Id} with Price={r.Price} leaked through the Min=100_000 lower bound"));
    }

    [Fact]
    public void MaxOnly_FiltersAboveMax()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Price, (decimal?)null, (decimal?)200_000).ToList();
        Assert.True(result.Count == 3,
            $"Null min with Max=200_000 must drop only the $500_000 row (id=4) and keep rows 1/2/3; got {result.Count} (ids=[{Ids(result)}])");
        Assert.DoesNotContain(result, r => r.Id == 4);
        Assert.All(result, r => Assert.True(r.Price <= 200_000m,
            $"Row id={r.Id} with Price={r.Price} leaked through the Max=200_000 upper bound"));
    }

    [Fact]
    public void MinAndMax_FiltersToInclusiveRange()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Price, (decimal?)100_000, (decimal?)200_000).ToList();
        Assert.True(result.Count == 2,
            $"Inclusive range [100_000, 200_000] must match exactly rows id=2 (100k) and id=3 (200k); got {result.Count} (ids=[{Ids(result)}])");
        Assert.Contains(result, r => r.Id == 2);
        Assert.Contains(result, r => r.Id == 3);
        Assert.DoesNotContain(result, r => r.Id == 1 || r.Id == 4);
    }

    [Fact]
    public void SwappedMinMax_ReturnsZeroRows()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Price, (decimal?)500_000, (decimal?)100_000).ToList();
        Assert.True(result.Count == 0,
            $"Swapped bounds (min=500_000 > max=100_000) define an empty range and must return no rows; got {result.Count} (ids=[{Ids(result)}])");
    }

    [Fact]
    public void IntRange_FiltersByYear()
    {
        var result = _context.BoatListings.WhereInRange(b => b.Year, (int?)1995, (int?)2015).ToList();
        Assert.True(result.Count == 2,
            $"Year range [1995,2015] must match exactly the year=2000 and year=2010 rows; got {result.Count} (ids=[{Ids(result)}])");
        Assert.Contains(result, r => r.Year == 2000);
        Assert.Contains(result, r => r.Year == 2010);
        Assert.All(result, r => Assert.True(r.Year >= 1995 && r.Year <= 2015,
            $"Row id={r.Id} with Year={r.Year} fell outside the inclusive [1995,2015] year range"));
    }

    [Fact]
    public void NullableSelector_HonoursNullValues()
    {
        // Year is int? — entries without a year should not be included when min is set
        _context.BoatListings.Add(new BoatListing { Id = 99, Title = "no-year", Source = "test", SourceUrl = "u", Price = 75_000, Year = null, IsActive = true });
        _context.SaveChanges();

        var result = _context.BoatListings.WhereInRange(b => b.Year, (int?)1995, (int?)null).ToList();
        Assert.DoesNotContain(result, r => r.Id == 99);
        Assert.All(result, r => Assert.True(r.Year.HasValue,
            $"Row id={r.Id} with null Year leaked through Min=1995 — null nullable values must be excluded when a min bound is set"));
    }
}
