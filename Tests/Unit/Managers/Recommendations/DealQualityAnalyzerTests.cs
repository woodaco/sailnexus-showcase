using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Recommendations;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for DealQualityAnalyzer — the slice of the former
/// RecommendationManager god-class that owns the multi-factor deal-quality
/// score (price / condition / market / location / timing) plus SWOT narrative.
///
/// Migrated from the legacy RecommendationManagerTests during T-0688 Wave E.
/// </summary>
public class DealQualityAnalyzerTests : TestBase
{
    private readonly Mock<IUserService> _mockUserService;
    private readonly RecommendationPricingHelpers _pricingHelpers;
    private readonly RecommendationMarketTimingHelpers _marketTimingHelpers;
    private readonly RecommendationDealHelpers _dealHelpers;
    private readonly Mock<ISwotBuilder> _mockSwotBuilder;
    private readonly Mock<ILogger<DealQualityAnalyzer>> _mockLogger;
    private readonly DealQualityAnalyzer _sut;

    public DealQualityAnalyzerTests()
    {
        _mockUserService = new Mock<IUserService>();
        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _mockSwotBuilder = new Mock<ISwotBuilder>();
        _mockSwotBuilder
            .Setup(x => x.BuildAsync(It.IsAny<SailNexus.Models.Listings.BoatListing>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SwotAnalysis());

        // W7-7: RecommendationPricingHelpers now depends on IPriceModelClient
        // so it can use the trained ML baseline. Tests get a no-op mock that
        // returns null → the helper falls through to the heuristic cascade.
        var mockPriceModel = new Mock<IPriceModelClient>();
        mockPriceModel
            .Setup(x => x.PredictAsync(It.IsAny<PythonPricePredictionFeatures>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PythonPricePrediction?)null);
        _pricingHelpers = new RecommendationPricingHelpers(DbContext, mockPriceModel.Object, CreateMockLogger<RecommendationPricingHelpers>().Object);
        _marketTimingHelpers = new RecommendationMarketTimingHelpers(DbContext, CreateMockLogger<RecommendationMarketTimingHelpers>().Object);
        _dealHelpers = new RecommendationDealHelpers(DbContext, _mockUserService.Object, CreateMockLogger<RecommendationDealHelpers>().Object);
        _mockLogger = CreateMockLogger<DealQualityAnalyzer>();

        _sut = new DealQualityAnalyzer(
            DbContext,
            _pricingHelpers,
            _marketTimingHelpers,
            _dealHelpers,
            _mockSwotBuilder.Object,
            _mockLogger.Object);
    }

    [Fact]
    public async Task AnalyzeDealQualityAsync_WithValidBoat_ShouldReturnDealScore()
    {
        var boat = TestFixtures.CreateTestBoatListing(1, "Catalina", 75000m);
        boat.IsActive = true;
        await DbContext.BoatListings.AddAsync(boat);
        await DbContext.SaveChangesAsync();

        var preferences = new UserPreferences
        {
            MinPrice = 50000,
            MaxPrice = 100000,
            MinLength = 30,
            MaxLength = 40
        };

        var result = await _sut.AnalyzeDealQualityAsync(1, preferences);

        Assert.NotNull(result);
        Assert.True(result.OverallScore >= 0);
    }

    [Fact]
    public async Task AnalyzeDealQualityAsync_WithNonExistentBoat_ShouldThrowArgumentException()
    {
        var preferences = new UserPreferences();

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.AnalyzeDealQualityAsync(999, preferences));
    }
}
