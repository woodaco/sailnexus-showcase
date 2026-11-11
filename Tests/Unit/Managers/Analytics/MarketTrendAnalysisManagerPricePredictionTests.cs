using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.Data;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;
using SailNexus.Services.Integration;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Analytics;

[Trait("Category", "Unit")]
public sealed class MarketTrendAnalysisManagerPricePredictionTests : IDisposable
{
    private readonly SailboatNexusContext _db;

    public MarketTrendAnalysisManagerPricePredictionTests()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"PricePrediction_{Guid.NewGuid()}")
            .Options;
        _db = new SailboatNexusContext(options);
    }

    // --- Branch 1: BoatListingId > 0 but listing does not exist ---

    [Fact]
    public async Task GetPricePredictions_WithNonExistentListingId_ThrowsArgumentException()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var priceModelClient = new Mock<IPriceModelClient>();
        priceModelClient.Setup(c => c.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);

        var manager = new MarketTrendAnalysisManager(
            _db,
            Mock.Of<ILogger<MarketTrendAnalysisManager>>(),
            cache.Object,
            priceModelClient.Object);

        var request = new SailNexus.DTOs.Analytics.PricePredictionRequest
        {
            BoatListingId = 99999,
            TimeHorizon = "6months",
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => manager.GetPricePredictionsAsync(request, CancellationToken.None));
        Assert.Contains("Boat listing 99999 not found", exception.Message);
    }

    // --- Branch 2: BoatListingId == 0 and Make is null/whitespace ---

    [Fact]
    public async Task GetPricePredictions_WithNullMake_ThrowsArgumentException()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var priceModelClient = new Mock<IPriceModelClient>();
        priceModelClient.Setup(c => c.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);

        var manager = new MarketTrendAnalysisManager(
            _db,
            Mock.Of<ILogger<MarketTrendAnalysisManager>>(),
            cache.Object,
            priceModelClient.Object);

        var request = new SailNexus.DTOs.Analytics.PricePredictionRequest
        {
            BoatListingId = 0,
            Make = null,
            TimeHorizon = "6months",
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => manager.GetPricePredictionsAsync(request, CancellationToken.None));
        Assert.Contains("Provide either a boat listing id or at least a make plus one of (length, year, model)", exception.Message);
    }

    [Fact]
    public async Task GetPricePredictions_WithWhitespaceMake_ThrowsArgumentException()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var priceModelClient = new Mock<IPriceModelClient>();
        priceModelClient.Setup(c => c.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);

        var manager = new MarketTrendAnalysisManager(
            _db,
            Mock.Of<ILogger<MarketTrendAnalysisManager>>(),
            cache.Object,
            priceModelClient.Object);

        var request = new SailNexus.DTOs.Analytics.PricePredictionRequest
        {
            BoatListingId = 0,
            Make = "   ",
            TimeHorizon = "6months",
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => manager.GetPricePredictionsAsync(request, CancellationToken.None));
        Assert.Contains("Provide either a boat listing id or at least a make plus one of (length, year, model)", exception.Message);
    }

    // --- Branch 3: Make-only path with zero active listings for that make ---

    [Fact]
    public async Task GetPricePredictions_MakeOnlyWithNoActiveListings_ThrowsArgumentException()
    {
        var cache = new Mock<IAnalyticsCache>();
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var priceModelClient = new Mock<IPriceModelClient>();
        priceModelClient.Setup(c => c.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);

        var manager = new MarketTrendAnalysisManager(
            _db,
            Mock.Of<ILogger<MarketTrendAnalysisManager>>(),
            cache.Object,
            priceModelClient.Object);

        var request = new SailNexus.DTOs.Analytics.PricePredictionRequest
        {
            BoatListingId = 0,
            Make = "NonExistentMake",
            TimeHorizon = "6months",
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => manager.GetPricePredictionsAsync(request, CancellationToken.None));
        Assert.Contains("Not enough active NonExistentMake listings to anchor a forecast", exception.Message);
    }

    // --- Branch 4: Make-only path with 3 seeded listings → anchors on median (35) ---

    [Fact]
    public async Task GetPricePredictions_MakeOnlyWithThreeListings_AnchorsOnMedianLength()
    {
        // Seed three active listings for the same make+model with lengths 30, 35, 40.
        // Median of [30, 35, 40] = 35 (lengths.Count / 2 = 1, lengths[1] = 35).
        // Model must be "" (empty string) because the synthetic target listing
        // sets Model = request.Model ?? "" and the comparables query matches on exact Model.
        _db.BoatListings.AddRange(
            new BoatListing
            {
                Title = "TestBoat A",
                SourceUrl = "https://test.com/a",
                Source = "Test",
                Make = "TestMake",
                Model = "",
                Price = 30_000m,
                BoatType = "Sailboat",
                IsActive = true,
                IsDeleted = false,
                LengthOverall = 30m,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow,
            },
            new BoatListing
            {
                Title = "TestBoat B",
                SourceUrl = "https://test.com/b",
                Source = "Test",
                Make = "TestMake",
                Model = "",
                Price = 35_000m,
                BoatType = "Sailboat",
                IsActive = true,
                IsDeleted = false,
                LengthOverall = 35m,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow,
            },
            new BoatListing
            {
                Title = "TestBoat C",
                SourceUrl = "https://test.com/c",
                Source = "Test",
                Make = "TestMake",
                Model = "",
                Price = 40_000m,
                BoatType = "Sailboat",
                IsActive = true,
                IsDeleted = false,
                LengthOverall = 40m,
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastUpdatedDate = DateTime.UtcNow,
            });
        _db.SaveChanges();

        var cache = new Mock<IAnalyticsCache>();
        // Pass-through: execute the factory so the cascade runs (Tier 2 → Tier 3).
        cache.Setup(c => c.GetOrSetAsync(
                It.IsAny<string>(),
                It.IsAny<Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>>>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, Func<Task<SailNexus.DTOs.Analytics.PricePredictionDto>> factory, TimeSpan? _, CancellationToken _) => factory());

        var priceModelClient = new Mock<IPriceModelClient>();
        priceModelClient.Setup(c => c.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);

        var manager = new MarketTrendAnalysisManager(
            _db,
            Mock.Of<ILogger<MarketTrendAnalysisManager>>(),
            cache.Object,
            priceModelClient.Object);

        var request = new SailNexus.DTOs.Analytics.PricePredictionRequest
        {
            BoatListingId = 0,
            Make = "TestMake",
            TimeHorizon = "6months",
        };

        // The make-only path with 3 listings should succeed without throwing.
        // The anchor length (median = 35) is used to synthesize a BoatListing
        // passed to the heuristic tier; the returned PricePredictionDto's
        // LengthOverall on the synthetic listing is not directly observable on
        // the DTO (the DTO carries PredictedPrice, ConfidenceScore, etc. but
        // not the anchor length itself). We assert success + that the heuristic
        // tier produced a prediction (Source = Heuristic, PredictedPrice set).
        var result = await manager.GetPricePredictionsAsync(request, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(SailNexus.DTOs.Analytics.PredictionStatus.Ok, result.Status);
        Assert.Equal(SailNexus.DTOs.Analytics.PricePredictionSource.Heuristic, result.Source);
        Assert.NotNull(result.PredictedPrice);
    }

    public void Dispose() => _db.Dispose();
}
