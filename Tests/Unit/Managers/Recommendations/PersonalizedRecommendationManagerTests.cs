using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Infrastructure;
using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Models.Common;
using SailNexus.Services;
using SailNexus.Services.ABTesting;
using SailNexus.Services.Boats;
using SailNexus.Services.Location;
using SailNexus.Services.Market;
using SailNexus.Services.Recommendations;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for PersonalizedRecommendationManager — the slice of the
/// former RecommendationManager god-class that owns the dense personalized
/// recommendation pipeline (AI-readiness gate, cache, A/B strategy).
///
/// Migrated from the legacy RecommendationManagerTests during T-0688 Wave E
/// when the god-class was split into 6 narrow managers.
/// </summary>
public class PersonalizedRecommendationManagerTests : TestBase
{
    private readonly Mock<IDistributedCache> _mockDistributedCache;
    private readonly IMemoryCache _memoryCache;
    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<IServiceDiscoveryService> _mockServiceDiscovery;
    private readonly Mock<ISemanticServiceHealthClient> _mockSemanticHealth;
    private readonly Mock<ISemanticRecommendationsClient> _mockSemanticRecommendations;
    private readonly Mock<IRecommendationPersistenceService> _mockPersistenceService;
    private readonly Mock<IServiceScopeFactory> _mockServiceScopeFactory;
    private readonly Mock<IABTestingService> _mockABTestingService;
    private readonly Mock<IBoatAnalysisPersistenceService> _mockAnalysisPersistenceService;
    private readonly Mock<IMarketContextService> _mockMarketContextService;
    private readonly Mock<IDealAnalysisEngine> _mockDealAnalysisEngine;
    private readonly RecommendationScoringHelpers _scoringHelpers;
    private readonly RecommendationBehaviorHelpers _behaviorHelpers;
    private readonly RecommendationDealHelpers _dealHelpers;
    private readonly RecommendationSeasonalHelpers _seasonalHelpers;
    private readonly Mock<ILogger<PersonalizedRecommendationManager>> _mockLogger;
    private readonly PersonalizedRecommendationManager _sut;

    public PersonalizedRecommendationManagerTests()
    {
        _mockDistributedCache = new Mock<IDistributedCache>();
        _memoryCache = TestFixtures.CreateMockMemoryCache();
        _mockUserService = new Mock<IUserService>();
        _mockServiceDiscovery = new Mock<IServiceDiscoveryService>();
        _mockSemanticHealth = new Mock<ISemanticServiceHealthClient>();
        _mockSemanticRecommendations = new Mock<ISemanticRecommendationsClient>();
        _mockPersistenceService = new Mock<IRecommendationPersistenceService>();
        _mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        _mockABTestingService = new Mock<IABTestingService>();
        _mockAnalysisPersistenceService = new Mock<IBoatAnalysisPersistenceService>();
        _mockMarketContextService = new Mock<IMarketContextService>();
        _mockMarketContextService
            .Setup(x => x.GetAsync(It.IsAny<SailNexus.DTOs.Market.MarketQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SailNexus.DTOs.Market.MarketContext());

        _mockDealAnalysisEngine = new Mock<IDealAnalysisEngine>();
        _mockDealAnalysisEngine
            .Setup(x => x.CalculateDealScoresAsync(
                It.IsAny<IReadOnlyCollection<SailNexus.Models.Listings.BoatListing>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, (decimal Score, ScoreBasis Basis)>());
        _mockDealAnalysisEngine
            .Setup(x => x.CalculateDealScore(It.IsAny<SailNexus.Models.Listings.BoatListing>()))
            .Returns(50m);

        _mockAnalysisPersistenceService
            .Setup(x => x.GetStoredAnalysesAsync(
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, AIAnalysisBundle>());

        _mockPersistenceService
            .Setup(x => x.GetUserRejectedBoatIdsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<int>());

        _mockLogger = CreateMockLogger<PersonalizedRecommendationManager>();

        // Service discovery: healthy by default (so EnsureAIServiceReadyAsync passes).
        _mockServiceDiscovery.Setup(x => x.IsServiceHealthyAsync(It.IsAny<string>()))
            .ReturnsAsync(true);
        _mockServiceDiscovery.Setup(x => x.WaitForServiceReadyAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Semantic service: report unavailable by default so the taste-vector
        // fast path bails out and the test exercises the standard pipeline.
        _mockSemanticHealth.Setup(x => x.IsServiceReadyAsync())
            .ReturnsAsync(false);

        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _scoringHelpers = new RecommendationScoringHelpers(DbContext, CreateMockLogger<RecommendationScoringHelpers>().Object);
        _behaviorHelpers = new RecommendationBehaviorHelpers(DbContext, _mockUserService.Object, CreateMockLogger<RecommendationBehaviorHelpers>().Object);
        _dealHelpers = new RecommendationDealHelpers(DbContext, _mockUserService.Object, CreateMockLogger<RecommendationDealHelpers>().Object);
        _seasonalHelpers = new RecommendationSeasonalHelpers(DbContext, CreateMockLogger<RecommendationSeasonalHelpers>().Object);

        _sut = new PersonalizedRecommendationManager(
            DbContext,
            _mockDistributedCache.Object,
            _memoryCache,
            _mockUserService.Object,
            _mockServiceDiscovery.Object,
            _mockSemanticHealth.Object,
            _mockSemanticRecommendations.Object,
            _mockPersistenceService.Object,
            _mockServiceScopeFactory.Object,
            _mockABTestingService.Object,
            _mockAnalysisPersistenceService.Object,
            _mockMarketContextService.Object,
            _mockDealAnalysisEngine.Object,
            _scoringHelpers,
            _behaviorHelpers,
            _dealHelpers,
            _seasonalHelpers,
            new Mock<IGeocodingService>().Object,
            _mockLogger.Object);
    }

    [Fact]
    public async Task GetPersonalizedRecommendationsAsync_WhenAIServiceNotReady_ShouldThrowException()
    {
        var userId = "user123";
        var request = CreateTestRecommendationRequest();

        _mockServiceDiscovery.Setup(x => x.IsServiceHealthyAsync("python-llm"))
            .ReturnsAsync(false);
        _mockServiceDiscovery.Setup(x => x.WaitForServiceReadyAsync("python-llm", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.GetPersonalizedRecommendationsAsync(userId, request));
    }

    [Fact]
    public async Task GetPersonalizedRecommendationsAsync_WithCachedResult_ShouldReturnFromCache()
    {
        var userId = "user123";
        var request = CreateTestRecommendationRequest();
        var cachedResult = new RecommendationResult
        {
            Recommendations = new List<BoatRecommendationDto>
            {
                new() { BoatId = 1, Title = "Cached Boat", RecommendationScore = 95 }
            },
            PersonalizationScore = new PersonalizationScore { Score = 85 }
        };

        var cachedJson = System.Text.Json.JsonSerializer.Serialize(cachedResult);
        _mockDistributedCache.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(System.Text.Encoding.UTF8.GetBytes(cachedJson));

        var result = await _sut.GetPersonalizedRecommendationsAsync(userId, request);

        Assert.NotNull(result);
        Assert.Single(result.Recommendations);
        Assert.Equal("Cached Boat", result.Recommendations[0].Title);
    }

    [Fact]
    public async Task GetPersonalizedRecommendationsAsync_WithValidUser_ShouldCallABTestingService()
    {
        var userId = "1";
        var request = CreateTestRecommendationRequest();
        await SeedTestBoatListingsAsync();

        _mockABTestingService.Setup(x => x.GetRecommendationStrategyConfigAsync(It.IsAny<int>()))
            .ReturnsAsync(new RecommendationStrategyConfig
            {
                ExperimentId = "exp123",
                VariantId = "variant_a",
                Strategy = "collaborative_filtering"
            });

        _mockDistributedCache.Setup(x => x.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var result = await _sut.GetPersonalizedRecommendationsAsync(userId, request);

        _mockABTestingService.Verify(x => x.GetRecommendationStrategyConfigAsync(1), Times.Once);
    }

    [Fact]
    public async Task GetPersonalizedRecommendationsAsync_WhenAiServiceUnhealthy_ShouldThrowInvalidOperationException()
    {
        // EnsureAIServiceReadyAsync fast-fails (no blocking wait) when python-llm
        // isn't healthy — the dashboard hits this on first page load and a 60s
        // block stalled every tab behind it. The controller maps the exception
        // to a 503 and SignalR notifies the client when python-llm comes up.
        var userId = "user123";
        var request = CreateTestRecommendationRequest();

        _mockServiceDiscovery.Setup(x => x.IsServiceHealthyAsync("python-llm"))
            .ReturnsAsync(false);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.GetPersonalizedRecommendationsAsync(userId, request));
    }

    private static RecommendationRequest CreateTestRecommendationRequest()
    {
        return new RecommendationRequest
        {
            Count = 10,
            MinPrice = 50000,
            MaxPrice = 150000,
            MinLength = 30,
            MaxLength = 50,
            PreferredLocations = new List<string> { "Florida", "California" },
            BoatTypes = new List<string> { "Sailboat" }
        };
    }

    private async Task SeedTestBoatListingsAsync()
    {
        var boats = TestFixtures.CreateTestBoatListings(5);
        foreach (var boat in boats)
        {
            boat.State = "Florida";
            boat.Country = "USA";
            boat.BoatType = "Sailboat";
            boat.IsActive = true;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();
    }
}
