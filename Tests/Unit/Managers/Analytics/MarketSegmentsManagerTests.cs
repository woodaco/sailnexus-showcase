using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Analytics;

[Trait("Category", "Unit")]
public sealed class MarketSegmentsManagerTests : TestBase
{
    private readonly Mock<IAnalyticsCache> _cache;
    private readonly MarketSegmentsManager _sut;

    public MarketSegmentsManagerTests()
    {
        _cache = new Mock<IAnalyticsCache>();
        // Pass-through cache: always invoke the factory so the SUT's query
        // path under test is exercised (no cached hits masking behavior).
        // GetOrSetAsync<T> is called with T = List<MarketSegmentDto>, so the
        // factory is Func<Task<List<MarketSegmentDto>>>. Matching the wrong
        // generic (a bare MarketSegmentDto) means Moq falls back to a
        // completed task holding null, masking the SUT's real result.
        _cache
            .Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<List<SemanticDto.MarketSegmentDto>>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<List<SemanticDto.MarketSegmentDto>>> factory, TimeSpan? _, CancellationToken _) => factory());

        _sut = new MarketSegmentsManager(
            DbContext,
            CreateMockLogger<MarketSegmentsManager>().Object,
            _cache.Object);
    }

    // (1) Zero active listings -> empty list, no exception.
    [Fact]
    public async Task GetMarketSegmentsAsync_WithNoListings_ReturnsEmptyList()
    {
        var segments = await _sut.GetMarketSegmentsAsync();

        Assert.NotNull(segments);
        Assert.Empty(segments);
    }

    [Fact]
    public async Task GetMarketSegmentsAsync_WhenOnlyDeletedOrInactiveListingsExist_ReturnsEmptyList()
    {
        DbContext.BoatListings.AddRange(
            MakeListing(BoatType: "Sailboat", Price: 50_000, IsActive: true, IsDeleted: true),
            MakeListing(BoatType: "Sailboat", Price: 60_000, IsActive: false, IsDeleted: false));
        await DbContext.SaveChangesAsync();

        var segments = await _sut.GetMarketSegmentsAsync();

        Assert.Empty(segments);
    }

    // (2) Soft-deleted / inactive listings are excluded from every segment's count.
    [Fact]
    public async Task GetMarketSegmentsAsync_WithMixedListings_ExcludesDeletedAndInactiveFromCounts()
    {
        // Three active Sailboats, plus one soft-deleted and one inactive Sailboat.
        DbContext.BoatListings.AddRange(
            MakeListing(BoatType: "Sailboat", Price: 50_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Sailboat", Price: 70_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Sailboat", Price: 90_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Sailboat", Price: 40_000, IsActive: true, IsDeleted: true),
            MakeListing(BoatType: "Sailboat", Price: 80_000, IsActive: false, IsDeleted: false));
        await DbContext.SaveChangesAsync();

        var segments = await _sut.GetMarketSegmentsAsync();

        Assert.Single(segments);
        var sailboat = segments[0];
        Assert.Equal("Sailboat", sailboat.SegmentName);
        Assert.Equal(3, sailboat.Count);
        // Average reflects only the three active listings: (50k+70k+90k)/3 = 70k.
        Assert.Equal(70_000m, sailboat.AveragePrice);
    }

    // (3) Listings sharing the grouping key (BoatType) collapse into one
    //     segment; a different BoatType lands in its own separate segment.
    [Fact]
    public async Task GetMarketSegmentsAsync_GroupsByBoatType_TwoTypes_YieldsTwoSegments()
    {
        DbContext.BoatListings.AddRange(
            MakeListing(BoatType: "Sailboat", Price: 50_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Sailboat", Price: 70_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Catamaran", Price: 300_000, IsActive: true, IsDeleted: false));
        await DbContext.SaveChangesAsync();

        var segments = await _sut.GetMarketSegmentsAsync();

        Assert.Equal(2, segments.Count);

        var sailboat = segments.First(s => s.SegmentName == "Sailboat");
        var catamaran = segments.First(s => s.SegmentName == "Catamaran");

        // Two Sailboats share a segment; the Catamaran is separate.
        Assert.Equal(2, sailboat.Count);
        Assert.Equal(1, catamaran.Count);
        // Segments are distinct DTOs, not collapsed together.
        Assert.NotSame(sailboat, catamaran);
        // Each type's market share is computed against the 3 active listings.
        Assert.Equal(66.67m, Math.Round(sailboat.MarketShare, 2));
        Assert.Equal(33.33m, Math.Round(catamaran.MarketShare, 2));
    }

    // Listings with a null/empty BoatType are filtered out of segmentation
    // (the manager's Where(b => !string.IsNullOrEmpty(b.BoatType)) guard).
    [Fact]
    public async Task GetMarketSegmentsAsync_WithNullBoatType_ExcludesListingFromSegments()
    {
        DbContext.BoatListings.AddRange(
            MakeListing(BoatType: null, Price: 10_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "", Price: 20_000, IsActive: true, IsDeleted: false),
            MakeListing(BoatType: "Sailboat", Price: 50_000, IsActive: true, IsDeleted: false));
        await DbContext.SaveChangesAsync();

        var segments = await _sut.GetMarketSegmentsAsync();

        Assert.Single(segments);
        Assert.Equal("Sailboat", segments[0].SegmentName);
        Assert.Equal(1, segments[0].Count);
    }

    private static BoatListing MakeListing(
        string? BoatType,
        decimal Price,
        bool IsActive,
        bool IsDeleted) => new()
    {
        Title = $"{BoatType ?? "Unknown"} Listing",
        SourceUrl = "https://test.com/listing",
        Source = "Test",
        Make = "TestMake",
        Model = "TestModel",
        BoatType = BoatType,
        Price = Price,
        IsActive = IsActive,
        IsDeleted = IsDeleted,
        FirstSeenDate = DateTime.UtcNow.AddDays(-10),
    };
}
