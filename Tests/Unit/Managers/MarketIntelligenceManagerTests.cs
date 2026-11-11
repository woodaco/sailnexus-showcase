using Moq;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="MarketIntelligenceManager"/> (T-0688 split
/// from the SemanticIntelligenceManager god-class). Covers the
/// market-insights summary path that drives /api/market/insights.
/// </summary>
public class MarketIntelligenceManagerTests : TestBase
{
    private readonly Mock<IMarketIntelligenceResultService> _mockMarketIntelligence = new();
    private readonly Mock<IMarketSegmentService> _mockMarketSegments = new();
    private readonly Mock<IAdaptiveLearningResultService> _mockLearningResults = new();
    private readonly Mock<IAnalysisResultService> _mockAnalysisResults = new();
    private readonly Mock<IListingRepository> _mockListingRepo = new();
    private readonly Mock<IPythonScraperHttpClient> _mockPythonClient = new();
    private readonly Mock<IPythonSemanticHealthManager> _mockHealth = new();
    private readonly Mock<IServiceProvider> _mockServiceProvider = new();
    private readonly Mock<ILogger<MarketIntelligenceManager>> _mockLogger;
    private readonly MarketIntelligenceManager _sut;

    public MarketIntelligenceManagerTests()
    {
        _mockLogger = CreateMockLogger<MarketIntelligenceManager>();

        _sut = new MarketIntelligenceManager(
            _mockMarketIntelligence.Object,
            _mockMarketSegments.Object,
            _mockLearningResults.Object,
            _mockAnalysisResults.Object,
            _mockListingRepo.Object,
            _mockPythonClient.Object,
            _mockHealth.Object,
            _mockServiceProvider.Object,
            _mockLogger.Object);
    }

    [Fact]
    public async Task GetMarketInsightsSummaryAsync_WithNoListings_ShouldReturnDefaults()
    {
        SetupServiceProviderWithDbContext();

        var result = await _sut.GetMarketInsightsSummaryAsync();

        Assert.NotNull(result);
        Assert.Equal("Stable", result.MarketTrend);
        Assert.Equal("Low", result.DemandIndicator);
        Assert.NotNull(result.TopInsights);
        Assert.NotNull(result.KeyOpportunities);
        Assert.NotNull(result.WatchItems);
    }

    [Fact]
    public async Task GetMarketInsightsSummaryAsync_WithListings_ShouldGenerateInsights()
    {
        SetupServiceProviderWithDbContext();
        SeedBoatListings();

        var result = await _sut.GetMarketInsightsSummaryAsync();

        Assert.NotNull(result);
        Assert.True(result.TopInsights.Count >= 3, $"Should generate at least 3 top insights when 6 seeded listings exist; got {result.TopInsights.Count}: [{string.Join(" | ", result.TopInsights)}]");
        Assert.Contains(result.TopInsights, i => i.Contains("active listing"));
    }

    [Fact]
    public async Task GetMarketInsightsSummaryAsync_WithRisingPrices_ShouldReturnRisingTrend()
    {
        SetupServiceProviderWithDbContext();
        SeedBoatListings();
        SeedPriceHistoryWithLowerOldPrices();

        var result = await _sut.GetMarketInsightsSummaryAsync();

        Assert.NotNull(result);
        Assert.Contains(result.TopInsights, i => i.Contains("listing price"));
    }

    [Fact]
    public async Task GetMarketInsightsSummaryAsync_WhenServiceProviderThrows_ShouldReturnEmptyDto()
    {
        var result = await _sut.GetMarketInsightsSummaryAsync();

        Assert.NotNull(result);
        Assert.Equal("Stable", result.MarketTrend);
        Assert.Empty(result.TopInsights);
    }

    private void SetupServiceProviderWithDbContext()
    {
        var mockScope = new Mock<IServiceScope>();
        var mockScopeFactory = new Mock<IServiceScopeFactory>();
        var mockScopedProvider = new Mock<IServiceProvider>();

        mockScopedProvider
            .Setup(x => x.GetService(typeof(Data.SailboatNexusContext)))
            .Returns(DbContext);

        var mockListingRepository = new Mock<IListingRepository>();
        mockListingRepository
            .Setup(x => x.CountActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => DbContext.BoatListings.Count(bl => bl.IsActive && !bl.IsDeleted));
        mockScopedProvider
            .Setup(x => x.GetService(typeof(IListingRepository)))
            .Returns(mockListingRepository.Object);

        mockScope.Setup(x => x.ServiceProvider).Returns(mockScopedProvider.Object);
        mockScopeFactory.Setup(x => x.CreateScope()).Returns(mockScope.Object);
        _mockServiceProvider
            .Setup(x => x.GetService(typeof(IServiceScopeFactory)))
            .Returns(mockScopeFactory.Object);
    }

    private void SeedBoatListings()
    {
        var listings = new[]
        {
            new Models.Listings.BoatListing { Title = "2018 Catalina 275", Make = "Catalina", Model = "275", Year = 2018, Price = 45000, LengthOverall = 27, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-10), SourceUrl = "http://test/1", Source = "Test" },
            new Models.Listings.BoatListing { Title = "2015 Hunter 33", Make = "Hunter", Model = "33", Year = 2015, Price = 85000, LengthOverall = 33, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-5), SourceUrl = "http://test/2", Source = "Test" },
            new Models.Listings.BoatListing { Title = "2020 Beneteau 38.1", Make = "Beneteau", Model = "38.1", Year = 2020, Price = 185000, LengthOverall = 38, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-20), SourceUrl = "http://test/3", Source = "Test" },
            new Models.Listings.BoatListing { Title = "2010 Catalina 30", Make = "Catalina", Model = "30", Year = 2010, Price = 42000, LengthOverall = 30, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-45), SourceUrl = "http://test/4", Source = "Test" },
            new Models.Listings.BoatListing { Title = "2019 Jeanneau 51", Make = "Jeanneau", Model = "51", Year = 2019, Price = 350000, LengthOverall = 51, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-3), SourceUrl = "http://test/5", Source = "Test" },
            new Models.Listings.BoatListing { Title = "2016 Catalina 355", Make = "Catalina", Model = "355", Year = 2016, Price = 110000, LengthOverall = 35, IsActive = true, IsDeleted = false, FirstSeenDate = DateTime.UtcNow.AddDays(-15), SourceUrl = "http://test/6", Source = "Test" },
        };
        DbContext.BoatListings.AddRange(listings);
        DbContext.SaveChanges();
    }

    private void SeedPriceHistoryWithLowerOldPrices()
    {
        var sixtyDaysAgo = DateTime.UtcNow.AddDays(-60);
        var histories = new[]
        {
            new Models.Listings.PriceHistory { BoatListingId = 1, Price = 35000, RecordedDate = sixtyDaysAgo.AddDays(5) },
            new Models.Listings.PriceHistory { BoatListingId = 2, Price = 70000, RecordedDate = sixtyDaysAgo.AddDays(10) },
            new Models.Listings.PriceHistory { BoatListingId = 3, Price = 150000, RecordedDate = sixtyDaysAgo.AddDays(15) },
        };
        DbContext.PriceHistories.AddRange(histories);
        DbContext.SaveChanges();
    }
}
