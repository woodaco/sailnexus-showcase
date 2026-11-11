using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="MarketComparableManager"/> covering the
/// generation, listing, and cleanup paths for boat-to-boat comparable
/// relationships.
/// </summary>
public class MarketComparableManagerTests : IDisposable
{
    private readonly SailboatNexusContext _context;
    private readonly Mock<IMarketAnalysisRepository> _mockMarketRepository;
    private readonly Mock<ILogger<MarketComparableManager>> _mockLogger;
    private readonly MarketComparableManager _sut;
    private bool _disposed;

    public MarketComparableManagerTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"MarketCompareTest_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);
        _context.Database.EnsureCreated();

        _mockMarketRepository = new Mock<IMarketAnalysisRepository>();
        _mockLogger = new Mock<ILogger<MarketComparableManager>>();

        _sut = new MarketComparableManager(_mockMarketRepository.Object, _context, _mockLogger.Object);
    }

    private async Task<BoatListing> SeedListingAsync(decimal price = 50000m, decimal? length = 30m, bool isActive = true)
    {
        var listing = new BoatListing
        {
            Title = "L",
            Make = "M",
            Model = "x",
            Year = 2015,
            Price = price,
            LengthOverall = length,
            Source = "Manual",
            SourceUrl = $"https://example.com/{Guid.NewGuid()}",
            FirstSeenDate = DateTime.UtcNow,
            LastSeenDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            IsActive = isActive,
        };
        _context.BoatListings.Add(listing);
        await _context.SaveChangesAsync();
        return listing;
    }

    [Fact]
    public void Constructor_NullMarketRepository_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MarketComparableManager(
            null!, _context, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_NullContext_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MarketComparableManager(
            _mockMarketRepository.Object, null!, _mockLogger.Object));
    }

    #region GenerateComparablesForListingAsync

    [Fact]
    public async Task GenerateComparablesForListingAsync_ListingMissing_NoOp()
    {
        await _sut.GenerateComparablesForListingAsync(boatListingId: 9999);

        _mockMarketRepository.Verify(
            r => r.GetMostSimilarListingsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateComparablesForListingAsync_NoSimilarListings_DoesNotPersistComparable()
    {
        var target = await SeedListingAsync(price: 50000m);
        _mockMarketRepository
            .Setup(r => r.GetMostSimilarListingsAsync(target.Id, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SimilarListingResult>());

        await _sut.GenerateComparablesForListingAsync(target.Id);

        _mockMarketRepository.Verify(
            r => r.AddOrUpdateComparableAsync(It.IsAny<MarketComparable>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateComparablesForListingAsync_BelowSimilarityThreshold_NotPersisted()
    {
        var target = await SeedListingAsync(price: 50000m);
        var other = await SeedListingAsync(price: 60000m);
        _mockMarketRepository
            .Setup(r => r.GetMostSimilarListingsAsync(target.Id, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SimilarListingResult>
            {
                new() { ListingId = other.Id, SimilarityScore = 50m },
            });

        await _sut.GenerateComparablesForListingAsync(target.Id);

        _mockMarketRepository.Verify(
            r => r.AddOrUpdateComparableAsync(It.IsAny<MarketComparable>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateComparablesForListingAsync_AboveThreshold_PersistsComparable()
    {
        var target = await SeedListingAsync(price: 50000m, length: 30m);
        var similar = await SeedListingAsync(price: 55000m, length: 32m);
        _mockMarketRepository
            .Setup(r => r.GetMostSimilarListingsAsync(target.Id, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SimilarListingResult>
            {
                new()
                {
                    ListingId = similar.Id,
                    SimilarityScore = 85m,
                    ReasonsSimilar = new List<string> { "same year" },
                },
            });

        await _sut.GenerateComparablesForListingAsync(target.Id);

        _mockMarketRepository.Verify(
            r => r.AddOrUpdateComparableAsync(It.Is<MarketComparable>(c =>
                c.BoatListingId == target.Id &&
                c.ComparableListingId == similar.Id &&
                c.SimilarityScore == 85m &&
                c.IsValid), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion

    #region GetComparablesForListingAsync

    [Fact]
    public async Task GetComparablesForListingAsync_DelegatesToRepository()
    {
        var expected = new List<MarketComparable>
        {
            new() { BoatListingId = 1, ComparableListingId = 2, SimilarityScore = 85m },
        };
        _mockMarketRepository
            .Setup(r => r.GetComparablesForListingAsync(1, It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _sut.GetComparablesForListingAsync(1);

        Assert.Same(expected, result);
    }

    #endregion

    #region CleanupOldComparablesAsync

    [Fact]
    public async Task CleanupOldComparablesAsync_InvalidatesComparablesTiedToInactiveListings()
    {
        var active = await SeedListingAsync(isActive: true);
        var inactive = await SeedListingAsync(isActive: false);
        var comparable = new MarketComparable
        {
            BoatListingId = active.Id,
            ComparableListingId = inactive.Id,
            SimilarityScore = 80m,
            IsValid = true,
            AnalysisDate = DateTime.UtcNow,
        };
        _context.MarketComparables.Add(comparable);
        await _context.SaveChangesAsync();

        await _sut.CleanupOldComparablesAsync();

        _mockMarketRepository.Verify(r => r.RemoveOldComparablesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once);
        var refreshed = await _context.MarketComparables.FirstAsync();
        Assert.False(refreshed.IsValid);
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _context.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
