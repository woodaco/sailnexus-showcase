using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Extensions;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using Xunit;

namespace SailNexus.Tests.Unit.Extensions;

public class MultiValueFilterExtensionsTests : IDisposable
{
    private readonly SailboatNexusContext _context;

    public MultiValueFilterExtensionsTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"multi-{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        _context.BoatListings.AddRange(
            new BoatListing { Id = 1, Title = "A", Source = "test", SourceUrl = "u", Price = 1, Make = "Catalina",  HullMaterial = "Fiberglass", SellerType = SellerType.Private, IsActive = true },
            new BoatListing { Id = 2, Title = "B", Source = "test", SourceUrl = "u", Price = 1, Make = "Beneteau",  HullMaterial = "Steel",       SellerType = SellerType.Dealer,  IsActive = true },
            new BoatListing { Id = 3, Title = "C", Source = "test", SourceUrl = "u", Price = 1, Make = "Hunter",    HullMaterial = "Fiberglass", SellerType = SellerType.Broker,  IsActive = true },
            new BoatListing { Id = 4, Title = "D", Source = "test", SourceUrl = "u", Price = 1, Make = "Valiant",   HullMaterial = "Aluminum",   SellerType = null,               IsActive = true });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public void NullValues_ReturnsAllRows()
    {
        var result = _context.BoatListings.WhereAnyMatches((IReadOnlyCollection<string>?)null, b => b.Make).ToList();
        Assert.True(
            result.Count == 4,
            $"WhereAnyMatches with null filter should be a no-op and return all 4 seeded rows, got {result.Count}.");
    }

    [Fact]
    public void EmptyValues_ReturnsAllRows()
    {
        var result = _context.BoatListings.WhereAnyMatches(new List<string>(), b => b.Make).ToList();
        Assert.True(
            result.Count == 4,
            $"WhereAnyMatches with empty filter should be a no-op and return all 4 seeded rows, got {result.Count}.");
    }

    [Fact]
    public void SingleValue_StringEquality()
    {
        var result = _context.BoatListings.WhereAnyMatches(new[] { "Catalina" }, b => b.Make).ToList();
        Assert.True(
            result.Count == 1,
            $"Expected exactly one match for Make='Catalina', got {result.Count}: [{string.Join(",", result.Select(r => r.Make))}].");
        Assert.True(
            result[0].Id == 1,
            $"Expected the Catalina seed row (Id=1), got Id={result[0].Id} (Make={result[0].Make}).");
    }

    [Fact]
    public void MultiValue_StringEquality()
    {
        var result = _context.BoatListings.WhereAnyMatches(new[] { "Catalina", "Beneteau" }, b => b.Make).ToList();
        var ids = result.Select(r => r.Id).OrderBy(i => i).ToList();
        Assert.True(
            ids.SequenceEqual(new[] { 1, 2 }),
            $"Expected rows for Catalina(Id=1) and Beneteau(Id=2), got [{string.Join(",", ids)}].");
    }

    [Fact]
    public void EnumOverload_NullableSelector()
    {
        var result = _context.BoatListings.WhereAnyMatches(new[] { SellerType.Dealer, SellerType.Broker }, b => b.SellerType).ToList();
        var ids = result.Select(r => r.Id).OrderBy(i => i).ToList();
        Assert.True(
            ids.SequenceEqual(new[] { 2, 3 }),
            $"Expected Dealer(Id=2) and Broker(Id=3) only — Private and null SellerType must be excluded, got [{string.Join(",", ids)}].");
    }

    [Fact]
    public void ContainsCi_SubstringMatchAcrossSelectors()
    {
        var result = _context.BoatListings
            .WhereAnyContainsCi(new[] { "fiber" }, b => b.HullMaterial)
            .ToList();
        Assert.True(
            result.Count == 2,
            $"Expected 2 rows whose HullMaterial contains 'fiber' (case-insensitive), got {result.Count}.");
        Assert.All(result, r => Assert.True(
            r.HullMaterial == "Fiberglass",
            $"Row Id={r.Id} matched 'fiber' but has unexpected HullMaterial='{r.HullMaterial}' (expected 'Fiberglass')."));
    }

    [Fact]
    public void ContainsCi_MultipleValuesOrTogether()
    {
        var result = _context.BoatListings
            .WhereAnyContainsCi(new[] { "STEEL", "alum" }, b => b.HullMaterial)
            .ToList();
        var ids = result.Select(r => r.Id).OrderBy(i => i).ToList();
        Assert.True(
            ids.SequenceEqual(new[] { 2, 4 }),
            $"Expected case-insensitive OR over ['STEEL','alum'] to match Steel(Id=2) and Aluminum(Id=4), got [{string.Join(",", ids)}].");
    }

    [Fact]
    public void ContainsCi_HandlesNullColumnValues()
    {
        _context.BoatListings.Add(new BoatListing { Id = 99, Title = "null-mat", Source = "test", SourceUrl = "u", Price = 1, HullMaterial = null, IsActive = true });
        _context.SaveChanges();

        var result = _context.BoatListings.WhereAnyContainsCi(new[] { "fiber" }, b => b.HullMaterial).ToList();
        Assert.False(
            result.Any(r => r.Id == 99),
            "Row Id=99 has null HullMaterial; ContainsCi must not throw or match null columns.");
    }
}
