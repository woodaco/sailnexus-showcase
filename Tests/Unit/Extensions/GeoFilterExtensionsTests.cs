using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Extensions;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Extensions;

public class GeoFilterExtensionsTests : IDisposable
{
    private readonly SailboatNexusContext _context;

    // Reference points (decimal precision matches BoatListing column type)
    private const decimal SanDiegoLat = 32.7157m;
    private const decimal SanDiegoLon = -117.1611m;
    private const decimal LosAngelesLat = 34.0522m;
    private const decimal LosAngelesLon = -118.2437m;
    private const decimal NewYorkLat = 40.7128m;
    private const decimal NewYorkLon = -74.0060m;

    public GeoFilterExtensionsTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"geo-{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        _context.BoatListings.AddRange(
            new BoatListing { Id = 1, Title = "SD",   Source = "t", SourceUrl = "u", Price = 1, Latitude = SanDiegoLat,  Longitude = SanDiegoLon,  IsActive = true },
            new BoatListing { Id = 2, Title = "LA",   Source = "t", SourceUrl = "u", Price = 1, Latitude = LosAngelesLat, Longitude = LosAngelesLon, IsActive = true },
            new BoatListing { Id = 3, Title = "NY",   Source = "t", SourceUrl = "u", Price = 1, Latitude = NewYorkLat,   Longitude = NewYorkLon,   IsActive = true },
            new BoatListing { Id = 4, Title = "noLoc", Source = "t", SourceUrl = "u", Price = 1, Latitude = null, Longitude = null, IsActive = true });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public void NullCoords_ReturnsAllRows()
    {
        var result = _context.BoatListings.WhereWithinRadiusKm(null, null, null).ToList();
        Assert.True(
            result.Count == 4,
            $"Null lat/lon/radius must be a no-op pass-through (4 seeded rows including the null-location one); got {result.Count}.");
    }

    [Fact]
    public void RadiusKm_FiltersToWithinDistance()
    {
        // SD ↔ LA ≈ 180 km; NY ≈ 3900 km. With 250 km radius from SD → SD + LA only.
        var result = _context.BoatListings.WhereWithinRadiusKm(32.7157d, -117.1611d, 250).ToList();
        Assert.True(
            result.Count == 2,
            $"250 km radius from San Diego should match SD (0 km) + LA (~180 km) and exclude NY (~3900 km) and the null-location row; got {result.Count}: [{string.Join(",", result.Select(r => r.Id))}].");
        Assert.Contains(result, r => r.Id == 1);
        Assert.Contains(result, r => r.Id == 2);
        Assert.DoesNotContain(result, r => r.Id == 3);
        Assert.DoesNotContain(result, r => r.Id == 4);
    }

    [Fact]
    public void RadiusMiles_ConvertsAndFilters()
    {
        // 250 mi ≈ 402 km — still excludes NY.
        var result = _context.BoatListings.WhereWithinRadiusMiles(32.7157d, -117.1611d, 250).ToList();
        Assert.True(
            result.Count == 2,
            $"250 mi (~402 km) radius from SD must convert miles→km then include SD + LA only; got {result.Count}: [{string.Join(",", result.Select(r => r.Id))}].");
        Assert.DoesNotContain(result, r => r.Id == 3);
    }

    [Fact]
    public void BoundingBox_NullBounds_ReturnsAllRows()
    {
        var result = _context.BoatListings.WhereInBoundingBox(null, null, null, null).ToList();
        Assert.True(
            result.Count == 4,
            $"All-null bounding box must be a pass-through returning all 4 seeded rows; got {result.Count}.");
    }

    [Fact]
    public void BoundingBox_NormalBox_FiltersInside()
    {
        // Box covering Southern California only
        var result = _context.BoatListings.WhereInBoundingBox(
            north: 35.0d, south: 32.0d, east: -116.0d, west: -120.0d).ToList();
        Assert.True(
            result.Count == 2,
            $"SoCal bbox (32-35N, -120 to -116E) should include SD + LA and exclude NY plus the null-location row; got {result.Count}: [{string.Join(",", result.Select(r => r.Id))}].");
        Assert.Contains(result, r => r.Id == 1);
        Assert.Contains(result, r => r.Id == 2);
    }

    [Fact]
    public void BoundingBox_AntiMeridian_WrapsCorrectly()
    {
        // Add a point near the antimeridian (Pacific)
        _context.BoatListings.Add(new BoatListing { Id = 50, Title = "Pacific", Source = "t", SourceUrl = "u", Price = 1, Latitude = 0m, Longitude = 179m, IsActive = true });
        _context.BoatListings.Add(new BoatListing { Id = 51, Title = "Pacific2", Source = "t", SourceUrl = "u", Price = 1, Latitude = 0m, Longitude = -179m, IsActive = true });
        _context.SaveChanges();

        // Bounding box that crosses antimeridian: west=170, east=-170 (eastward wrap)
        var result = _context.BoatListings.WhereInBoundingBox(
            north: 5d, south: -5d, east: -170d, west: 170d).ToList();
        Assert.Contains(result, r => r.Id == 50);
        Assert.Contains(result, r => r.Id == 51);
        Assert.DoesNotContain(result, r => r.Id == 1); // SD must not bleed in via wrap logic
        Assert.DoesNotContain(result, r => r.Id == 3); // NY must not bleed in via wrap logic
    }
}
