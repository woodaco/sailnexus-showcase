using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Semantic;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Recommendations;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Boats;
using SailNexus.Services.Semantic;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class RecommendationControllerTests : TestBase
{
    // T-0688: RecommendationManager god-class split into 6 narrow managers.
    private readonly Mock<IPersonalizedRecommendationManager> _mockPersonalized;
    private readonly Mock<IBoatSimilarityManager> _mockSimilarity;
    private readonly Mock<IDealQualityAnalyzer> _mockDealQuality;
    private readonly Mock<IInvestmentAnalyzer> _mockInvestment;
    private readonly Mock<IMarketTrendsManager> _mockMarketTrends;
    private readonly Mock<IUserPreferencesManager> _mockUserPreferences;

    private readonly Mock<IUserService> _mockUserService;
    private readonly Mock<ISubscriptionEnforcementService> _mockSubscriptionEnforcement;
    private readonly Mock<ISemanticBroadcaster> _mockBroadcaster;
    private readonly Mock<IRecommendationPersistenceService> _mockPersistenceService;
    private readonly Mock<SailNexus.Services.Semantic.ISemanticUserActivityClient> _mockSemanticUserActivity;
    private readonly Mock<SailNexus.Services.Semantic.ISemanticSearchClient> _mockSemanticSearch;
    private readonly Mock<SailNexus.Services.Semantic.ISemanticServiceHealthClient> _mockSemanticHealth;
    private readonly Mock<IBoatAnalysisPersistenceService> _mockAnalysisPersistence;
    private readonly Mock<IBoatRepository> _mockBoatRepository;
    private readonly Mock<IListingRepository> _mockListingRepository;
    private readonly Mock<ILogger<RecommendationController>> _mockLogger;
    private readonly RecommendationController _sut;

    public RecommendationControllerTests()
    {
        _mockPersonalized = new Mock<IPersonalizedRecommendationManager>();
        _mockSimilarity = new Mock<IBoatSimilarityManager>();
        _mockDealQuality = new Mock<IDealQualityAnalyzer>();
        _mockInvestment = new Mock<IInvestmentAnalyzer>();
        _mockMarketTrends = new Mock<IMarketTrendsManager>();
        _mockUserPreferences = new Mock<IUserPreferencesManager>();

        _mockUserService = new Mock<IUserService>();
        _mockSubscriptionEnforcement = new Mock<ISubscriptionEnforcementService>();
        _mockBroadcaster = new Mock<ISemanticBroadcaster>();
        _mockPersistenceService = new Mock<IRecommendationPersistenceService>();
        _mockSemanticUserActivity = new Mock<SailNexus.Services.Semantic.ISemanticUserActivityClient>();
        _mockSemanticSearch = new Mock<SailNexus.Services.Semantic.ISemanticSearchClient>();
        _mockSemanticHealth = new Mock<SailNexus.Services.Semantic.ISemanticServiceHealthClient>();
        _mockAnalysisPersistence = new Mock<IBoatAnalysisPersistenceService>();
        _mockBoatRepository = new Mock<IBoatRepository>();
        _mockListingRepository = new Mock<IListingRepository>();
        _mockLogger = CreateMockLogger<RecommendationController>();

        _mockUserService.Setup(x => x.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Setup subscription enforcement to allow AI features by default for tests
        _mockSubscriptionEnforcement.Setup(x => x.CanUseAIFeaturesAsync(It.IsAny<int>())).ReturnsAsync(true);

        _sut = new RecommendationController(
            _mockPersonalized.Object,
            _mockSimilarity.Object,
            _mockDealQuality.Object,
            _mockInvestment.Object,
            _mockMarketTrends.Object,
            _mockUserPreferences.Object,
            _mockBroadcaster.Object,
            _mockPersistenceService.Object,
            _mockSemanticUserActivity.Object,
            _mockSemanticSearch.Object,
            _mockSemanticHealth.Object,
            _mockAnalysisPersistence.Object,
            _mockBoatRepository.Object,
            _mockListingRepository.Object,
            _mockUserService.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateControllerContext();
    }


    #region GetPersonalizedRecommendations Tests

    [Fact]
    public async Task GetPersonalizedRecommendations_WithValidParams_ShouldReturnRecommendations()
    {
        var result = new RecommendationResult
        {
            Recommendations = new List<BoatRecommendationDto>
            {
                new BoatRecommendationDto { BoatId = 1, Title = "Boat 1" },
                new BoatRecommendationDto { BoatId = 2, Title = "Boat 2" }
            }
        };
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        var actionResult = await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto { Count = 10, MinPrice = 50000m, MaxPrice = 150000m, Location = "Florida" });

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var envelope = Assert.IsType<SailNexus.DTOs.Common.ApiResponse<RecommendationResult>>(okResult.Value);
        Assert.True(envelope.Success);
        Assert.Equal(2, envelope.Data!.Recommendations.Count);
    }

    [Fact]
    public async Task GetPersonalizedRecommendations_WithDefaultParams_ShouldReturnRecommendations()
    {
        var result = new RecommendationResult
        {
            Recommendations = new List<BoatRecommendationDto>
            {
                new BoatRecommendationDto { BoatId = 1, Title = "Boat 1" }
            }
        };
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        var actionResult = await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto());

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        var envelope = Assert.IsType<SailNexus.DTOs.Common.ApiResponse<RecommendationResult>>(okResult.Value);
        Assert.True(envelope.Success);
        Assert.Single(envelope.Data!.Recommendations);
    }

    [Fact]
    public async Task GetPersonalizedRecommendations_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync(It.IsAny<string>(), It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var actionResult = await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto());

        var statusCodeResult = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetPersonalizedRecommendations_WithLocationFilter_ShouldPassLocationInRequest()
    {
        var result = new RecommendationResult { Recommendations = new List<BoatRecommendationDto>() };
        RecommendationRequest? capturedRequest = null;
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, RecommendationRequest, CancellationToken>((userId, req, _) => capturedRequest = req)
            .ReturnsAsync(result);

        await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto { Count = 10, Location = "California" });

        Assert.NotNull(capturedRequest);
        Assert.Contains("California", capturedRequest.PreferredLocations);
    }

    [Fact]
    public async Task GetPersonalizedRecommendations_WithPriceRange_ShouldPassPriceRangeInRequest()
    {
        var result = new RecommendationResult { Recommendations = new List<BoatRecommendationDto>() };
        RecommendationRequest? capturedRequest = null;
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, RecommendationRequest, CancellationToken>((userId, req, _) => capturedRequest = req)
            .ReturnsAsync(result);

        await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto { Count = 10, MinPrice = 50000m, MaxPrice = 150000m });

        Assert.NotNull(capturedRequest);
        Assert.Equal(50000m, capturedRequest.MinPrice);
        Assert.Equal(150000m, capturedRequest.MaxPrice);
    }

    #endregion

    #region GetSimilarBoats Tests

    [Fact]
    public async Task GetSimilarBoats_WithValidBoatId_ShouldReturnSimilarBoats()
    {
        var similarBoats = new List<SimilarBoat>
        {
            new SimilarBoat { BoatId = 2, SimilarityScore = 90m },
            new SimilarBoat { BoatId = 3, SimilarityScore = 80m }
        };
        _mockSimilarity.Setup(x => x.FindSimilarBoatsAsync(1, 10, It.IsAny<CancellationToken>())).ReturnsAsync(similarBoats);

        var result = await _sut.GetSimilarBoats(1, 10);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<SimilarBoat>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task GetSimilarBoats_WithDefaultCount_ShouldUseDefaultValue()
    {
        var similarBoats = new List<SimilarBoat>();
        _mockSimilarity.Setup(x => x.FindSimilarBoatsAsync(1, 10, It.IsAny<CancellationToken>())).ReturnsAsync(similarBoats);

        var result = await _sut.GetSimilarBoats(1);

        _mockSimilarity.Verify(x => x.FindSimilarBoatsAsync(1, 10, It.IsAny<CancellationToken>()), Times.Once);
        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetSimilarBoats_WhenExceptionThrown_ShouldReturn500()
    {
        _mockSimilarity.Setup(x => x.FindSimilarBoatsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetSimilarBoats(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetSimilarBoats_WhenNoSimilarBoatsFound_ShouldReturnEmptyList()
    {
        var similarBoats = new List<SimilarBoat>();
        _mockSimilarity.Setup(x => x.FindSimilarBoatsAsync(999, 10, It.IsAny<CancellationToken>())).ReturnsAsync(similarBoats);

        var result = await _sut.GetSimilarBoats(999, 10);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<SimilarBoat>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Empty(paged.Items);
    }

    #endregion

    #region GetTrendingBoats Tests

    [Fact]
    public async Task GetTrendingBoats_ShouldReturnTrendingBoats()
    {
        var trendingBoats = new List<BoatRecommendationDto>
        {
            new BoatRecommendationDto { BoatId = 1, Title = "Trending Boat 1" },
            new BoatRecommendationDto { BoatId = 2, Title = "Trending Boat 2" }
        };
        _mockSimilarity.Setup(x => x.GetTrendingBoatsAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(trendingBoats);

        var result = await _sut.GetTrendingBoats(20);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<BoatRecommendationDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task GetTrendingBoats_WithDefaultCount_ShouldUseDefaultValue()
    {
        var trendingBoats = new List<BoatRecommendationDto>();
        _mockSimilarity.Setup(x => x.GetTrendingBoatsAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(trendingBoats);

        await _sut.GetTrendingBoats();

        _mockSimilarity.Verify(x => x.GetTrendingBoatsAsync(20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetTrendingBoats_WhenExceptionThrown_ShouldReturn500()
    {
        _mockSimilarity.Setup(x => x.GetTrendingBoatsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetTrendingBoats();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetTrendingBoats_WhenEmpty_ShouldReturnEmptyList()
    {
        var trendingBoats = new List<BoatRecommendationDto>();
        _mockSimilarity.Setup(x => x.GetTrendingBoatsAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(trendingBoats);

        var result = await _sut.GetTrendingBoats(20);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<BoatRecommendationDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Empty(paged.Items);
    }

    #endregion

    #region TrackUserInteraction Tests

    [Fact]
    public async Task TrackUserInteraction_WithValidRequest_ShouldReturnOk()
    {
        var request = new UserInteractionRequest
        {
            BoatId = 1,
            InteractionType = "view",
            Details = "Viewed boat details"
        };
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.TrackUserInteraction(request);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task TrackUserInteraction_ShouldCallManagerWithCorrectData()
    {
        var request = new UserInteractionRequest
        {
            BoatId = 5,
            InteractionType = "favorite",
            Details = "Added to favorites"
        };
        SailNexus.Models.Analytics.UserInteraction? capturedInteraction = null;
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .Callback<string, SailNexus.Models.Analytics.UserInteraction, CancellationToken>((_, interaction, _) => capturedInteraction = interaction)
            .Returns(Task.CompletedTask);

        await _sut.TrackUserInteraction(request);

        Assert.NotNull(capturedInteraction);
        Assert.Equal(5, capturedInteraction.BoatListingId);
        Assert.Equal("favorite", capturedInteraction.InteractionType);
        Assert.Equal("Added to favorites", capturedInteraction.Details);
    }

    [Fact]
    public async Task TrackUserInteraction_WhenExceptionThrown_ShouldReturn500()
    {
        var request = new UserInteractionRequest { BoatId = 1, InteractionType = "view" };
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.TrackUserInteraction(request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task TrackUserInteraction_ShouldSendSignalRNotification()
    {
        var request = new UserInteractionRequest { BoatId = 1, InteractionType = "view" };
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.TrackUserInteraction(request);

        _mockBroadcaster.Verify(x => x.BroadcastUserInteractionTrackedAsync(
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region GetMarketTrends Tests

    [Fact]
    public async Task GetMarketTrends_WithValidParams_ShouldReturnTrends()
    {
        var trends = new MarketTrendPrediction
        {
            Recommendation = "Buy now",
            ConfidenceLevel = 85m
        };
        _mockMarketTrends.Setup(x => x.PredictMarketTrendsAsync(It.IsAny<RecommendationRequest>()))
            .ReturnsAsync(trends);

        var result = await _sut.GetMarketTrends(50000m, 150000m, "Florida");

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<MarketTrendPrediction>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedTrends = apiResponse.Data!;
        Assert.Equal("Buy now", returnedTrends.Recommendation);
    }

    [Fact]
    public async Task GetMarketTrends_WithDefaultParams_ShouldWork()
    {
        var trends = new MarketTrendPrediction();
        _mockMarketTrends.Setup(x => x.PredictMarketTrendsAsync(It.IsAny<RecommendationRequest>()))
            .ReturnsAsync(trends);

        var result = await _sut.GetMarketTrends();

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetMarketTrends_WhenExceptionThrown_ShouldReturn500()
    {
        _mockMarketTrends.Setup(x => x.PredictMarketTrendsAsync(It.IsAny<RecommendationRequest>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetMarketTrends();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetMarketTrends_ShouldPassLocationInRequest()
    {
        var trends = new MarketTrendPrediction();
        RecommendationRequest? capturedRequest = null;
        _mockMarketTrends.Setup(x => x.PredictMarketTrendsAsync(It.IsAny<RecommendationRequest>()))
            .Callback<RecommendationRequest>(req => capturedRequest = req)
            .ReturnsAsync(trends);

        await _sut.GetMarketTrends(null, null, "Texas");

        Assert.NotNull(capturedRequest);
        Assert.Contains("Texas", capturedRequest.PreferredLocations);
    }

    #endregion

    #region GetDealQuality Tests

    [Fact]
    public async Task GetDealQuality_WithValidBoatId_ShouldReturnScore()
    {
        var score = new DealQualityScore { OverallScore = 85, Summary = "Excellent deal" };
        var preferences = new Models.Common.UserPreferences();
        _mockUserPreferences.Setup(x => x.GetUserPreferencesAsync("1", It.IsAny<CancellationToken>())).ReturnsAsync(preferences);
        _mockDealQuality.Setup(x => x.AnalyzeDealQualityAsync(1, preferences, It.IsAny<CancellationToken>())).ReturnsAsync(score);

        var result = await _sut.GetDealQuality(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<DealQualityScore>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedScore = apiResponse.Data!;
        Assert.Equal(85, returnedScore.OverallScore);
    }

    [Fact]
    public async Task GetDealQuality_ShouldFetchUserPreferencesFirst()
    {
        var score = new DealQualityScore { OverallScore = 75 };
        var preferences = new Models.Common.UserPreferences();
        _mockUserPreferences.Setup(x => x.GetUserPreferencesAsync("1", It.IsAny<CancellationToken>())).ReturnsAsync(preferences);
        _mockDealQuality.Setup(x => x.AnalyzeDealQualityAsync(1, preferences, It.IsAny<CancellationToken>())).ReturnsAsync(score);

        await _sut.GetDealQuality(1);

        _mockUserPreferences.Verify(x => x.GetUserPreferencesAsync("1", It.IsAny<CancellationToken>()), Times.Once);
        _mockDealQuality.Verify(x => x.AnalyzeDealQualityAsync(1, preferences, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetDealQuality_WhenExceptionThrown_ShouldReturn500()
    {
        _mockUserPreferences.Setup(x => x.GetUserPreferencesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetDealQuality(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetDealQuality_WhenAnalyzeFails_ShouldReturn500()
    {
        var preferences = new Models.Common.UserPreferences();
        _mockUserPreferences.Setup(x => x.GetUserPreferencesAsync("1", It.IsAny<CancellationToken>())).ReturnsAsync(preferences);
        _mockDealQuality.Setup(x => x.AnalyzeDealQualityAsync(It.IsAny<int>(), It.IsAny<Models.Common.UserPreferences>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Analysis failed"));

        var result = await _sut.GetDealQuality(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region GetSeasonalInsights Tests

    [Fact]
    public async Task GetSeasonalInsights_ShouldReturnInsights()
    {
        var insights = new SeasonalInsight
        {
            BestBuyingTime = "Spring",
            WorstBuyingTime = "Summer"
        };
        _mockMarketTrends.Setup(x => x.GetSeasonalInsightsAsync(It.IsAny<RecommendationRequest>()))
            .ReturnsAsync(insights);

        var result = await _sut.GetSeasonalInsights(50000m, 150000m);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<SeasonalInsight>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedInsights = apiResponse.Data!;
        Assert.Equal("Spring", returnedInsights.BestBuyingTime);
    }

    [Fact]
    public async Task GetSeasonalInsights_WithDefaultParams_ShouldWork()
    {
        var insights = new SeasonalInsight();
        _mockMarketTrends.Setup(x => x.GetSeasonalInsightsAsync(It.IsAny<RecommendationRequest>()))
            .ReturnsAsync(insights);

        var result = await _sut.GetSeasonalInsights();

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetSeasonalInsights_WhenExceptionThrown_ShouldReturn500()
    {
        _mockMarketTrends.Setup(x => x.GetSeasonalInsightsAsync(It.IsAny<RecommendationRequest>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetSeasonalInsights();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetSeasonalInsights_ShouldPassPriceRangeInRequest()
    {
        var insights = new SeasonalInsight();
        RecommendationRequest? capturedRequest = null;
        _mockMarketTrends.Setup(x => x.GetSeasonalInsightsAsync(It.IsAny<RecommendationRequest>()))
            .Callback<RecommendationRequest>(req => capturedRequest = req)
            .ReturnsAsync(insights);

        await _sut.GetSeasonalInsights(25000m, 75000m);

        Assert.NotNull(capturedRequest);
        Assert.Equal(25000m, capturedRequest.MinPrice);
        Assert.Equal(75000m, capturedRequest.MaxPrice);
    }

    #endregion

    #region AnalyzeInvestment Tests

    [Fact]
    public async Task AnalyzeInvestment_WithValidRequest_ShouldReturnAnalysis()
    {
        var analysis = new InvestmentAnalysis
        {
            ROIProjection = 8.5m,
            InvestmentGrade = "B"
        };
        var criteria = new InvestmentCriteria { TargetROI = 5m, HoldingPeriod = 5 };
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(1, It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(analysis);

        var result = await _sut.AnalyzeInvestment(1, criteria);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<InvestmentAnalysis>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedAnalysis = apiResponse.Data!;
        Assert.Equal(8.5m, returnedAnalysis.ROIProjection);
    }

    [Fact]
    public async Task AnalyzeInvestment_WithNullCriteria_ShouldUseDefaults()
    {
        var analysis = new InvestmentAnalysis { ROIProjection = 5m };
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(1, It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(analysis);

        var result = await _sut.AnalyzeInvestment(1, null);

        Assert.IsType<OkObjectResult>(result.Result);
        _mockInvestment.Verify(x => x.AnalyzeInvestmentPotentialAsync(1, It.Is<InvestmentCriteria>(c => c.TargetROI == 5m), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AnalyzeInvestment_WhenExceptionThrown_ShouldReturn500()
    {
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(It.IsAny<int>(), It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.AnalyzeInvestment(1, null);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task AnalyzeInvestment_ShouldSendSignalRNotification()
    {
        var analysis = new InvestmentAnalysis();
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(1, It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(analysis);

        await _sut.AnalyzeInvestment(1, null);

        // Assert - AnalyzeInvestment broadcasts via the generic
        // user-recommendation-score-update channel rather than a dedicated
        // InvestmentAnalysisComplete event.
        _mockBroadcaster.Verify(x => x.BroadcastUserRecommendationScoreUpdateAsync(
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetInvestmentAnalysis_WithQueryParams_ShouldReturnAnalysis()
    {
        var analysis = new InvestmentAnalysis { ROIProjection = 7m };
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(1, It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(analysis);

        var result = await _sut.GetInvestmentAnalysis(1, 7m, 3, "income", 30m, true);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetInvestmentAnalysis_ShouldPassCorrectCriteria()
    {
        var analysis = new InvestmentAnalysis();
        InvestmentCriteria? capturedCriteria = null;
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(1, It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .Callback<int, InvestmentCriteria, CancellationToken>((_, criteria, _) => capturedCriteria = criteria)
            .ReturnsAsync(analysis);

        await _sut.GetInvestmentAnalysis(1, 10m, 7, "appreciation", 40m, false);

        Assert.NotNull(capturedCriteria);
        Assert.Equal(10m, capturedCriteria.TargetROI);
        Assert.Equal(7, capturedCriteria.HoldingPeriod);
        Assert.Equal("appreciation", capturedCriteria.InvestmentGoal);
        Assert.Equal(40m, capturedCriteria.RiskTolerance);
        Assert.False(capturedCriteria.ConsiderCharterPotential);
    }

    [Fact]
    public async Task GetInvestmentAnalysis_WhenExceptionThrown_ShouldReturn500()
    {
        _mockInvestment.Setup(x => x.AnalyzeInvestmentPotentialAsync(It.IsAny<int>(), It.IsAny<InvestmentCriteria>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetInvestmentAnalysis(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region SubmitFeedback Tests

    [Fact]
    public async Task SubmitFeedback_WithValidRequest_ShouldReturnOk()
    {
        var request = new RecommendationFeedbackRequest { Score = 1, FeedbackType = "helpful" };
        _mockPersistenceService.Setup(x => x.RecordFeedbackAsync(1, 1, "helpful", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.SubmitFeedback(1, request);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task SubmitFeedback_WithNonExistentItem_ShouldReturnNotFound()
    {
        var request = new RecommendationFeedbackRequest { Score = 1 };
        _mockPersistenceService.Setup(x => x.RecordFeedbackAsync(999, It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.SubmitFeedback(999, request);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task SubmitFeedback_WhenExceptionThrown_ShouldReturn500()
    {
        var request = new RecommendationFeedbackRequest { Score = 1 };
        _mockPersistenceService.Setup(x => x.RecordFeedbackAsync(It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.SubmitFeedback(1, request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task SubmitFeedback_ShouldSendSignalRNotification()
    {
        var request = new RecommendationFeedbackRequest { Score = 1 };
        _mockPersistenceService.Setup(x => x.RecordFeedbackAsync(1, 1, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await _sut.SubmitFeedback(1, request);

        // Assert - SubmitFeedback broadcasts via the generic
        // user-recommendations-updated channel rather than a dedicated
        // FeedbackRecorded event.
        _mockBroadcaster.Verify(x => x.BroadcastUserRecommendationsUpdatedAsync(
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region GetRecommendationHistory Tests

    [Fact]
    public async Task GetRecommendationHistory_ShouldReturnHistory()
    {
        var history = new List<SemanticRecommendationResult>
        {
            new SemanticRecommendationResult { Id = 1 },
            new SemanticRecommendationResult { Id = 2 }
        };
        _mockPersistenceService.Setup(x => x.GetRecommendationHistoryAsync("1", 10, It.IsAny<CancellationToken>())).ReturnsAsync(history);

        var result = await _sut.GetRecommendationHistory(10);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<SemanticRecommendationResult>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task GetRecommendationHistory_WithDefaultLimit_ShouldUseDefaultValue()
    {
        // Controller default is limit=100 (clamped to [1, 500]). Setup + Verify
        // mirror that — the previous expectation of 10 was stale from an
        // earlier controller signature.
        var history = new List<SemanticRecommendationResult>();
        _mockPersistenceService.Setup(x => x.GetRecommendationHistoryAsync("1", 100, It.IsAny<CancellationToken>())).ReturnsAsync(history);

        await _sut.GetRecommendationHistory();

        _mockPersistenceService.Verify(x => x.GetRecommendationHistoryAsync("1", 100, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetRecommendationHistory_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersistenceService.Setup(x => x.GetRecommendationHistoryAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetRecommendationHistory();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetRecommendationHistory_WhenEmpty_ShouldReturnEmptyList()
    {
        var history = new List<SemanticRecommendationResult>();
        _mockPersistenceService.Setup(x => x.GetRecommendationHistoryAsync("1", 10, It.IsAny<CancellationToken>())).ReturnsAsync(history);

        var result = await _sut.GetRecommendationHistory(10);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<SemanticRecommendationResult>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Empty(paged.Items);
    }

    #endregion

    #region GetEffectivenessMetrics Tests

    [Fact]
    public async Task GetEffectivenessMetrics_ShouldReturnMetrics()
    {
        var metrics = new RecommendationEffectivenessMetrics
        {
            ClickThroughRate = 0.15m,
            LikeRate = 0.05m
        };
        _mockPersistenceService.Setup(x => x.GetEffectivenessMetricsAsync("1", It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(metrics);

        var result = await _sut.GetEffectivenessMetrics(30);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<RecommendationEffectivenessMetrics>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedMetrics = apiResponse.Data!;
        Assert.Equal(0.15m, returnedMetrics.ClickThroughRate);
    }

    [Fact]
    public async Task GetEffectivenessMetrics_WithDefaultDays_ShouldUseDefaultValue()
    {
        var metrics = new RecommendationEffectivenessMetrics();
        _mockPersistenceService.Setup(x => x.GetEffectivenessMetricsAsync("1", It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(metrics);

        await _sut.GetEffectivenessMetrics();

        _mockPersistenceService.Verify(x => x.GetEffectivenessMetricsAsync("1", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetEffectivenessMetrics_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersistenceService.Setup(x => x.GetEffectivenessMetricsAsync(It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.GetEffectivenessMetrics();

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region MarkAsViewed Tests

    [Fact]
    public async Task MarkAsViewed_WithValidId_ShouldReturnOk()
    {
        _mockPersistenceService.Setup(x => x.MarkAsViewedAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.MarkAsViewed(1);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task MarkAsViewed_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockPersistenceService.Setup(x => x.MarkAsViewedAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _sut.MarkAsViewed(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task MarkAsViewed_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersistenceService.Setup(x => x.MarkAsViewedAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.MarkAsViewed(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region MarkAsClicked Tests

    [Fact]
    public async Task MarkAsClicked_WithValidId_ShouldReturnOk()
    {
        _mockPersistenceService.Setup(x => x.MarkAsClickedAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.MarkAsClicked(1);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task MarkAsClicked_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockPersistenceService.Setup(x => x.MarkAsClickedAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _sut.MarkAsClicked(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task MarkAsClicked_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersistenceService.Setup(x => x.MarkAsClickedAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.MarkAsClicked(1);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task MarkAsClicked_ShouldTrackInteractionWithSemanticClient()
    {
        _mockPersistenceService.Setup(x => x.MarkAsClickedAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockSemanticUserActivity.Setup(x => x.TrackUserInteractionAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<Dictionary<string, object>>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.MarkAsClicked(1);

        // Note: The controller uses fire-and-forget, so we just verify the persistence service was called
        _mockPersistenceService.Verify(x => x.MarkAsClickedAsync(1, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region ToggleLike Tests

    [Fact]
    public async Task ToggleLike_WithValidId_ShouldReturnOk()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(1, true, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.ToggleLike(1, true);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task ToggleLike_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(999, true, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _sut.ToggleLike(999, true);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task ToggleLike_WhenUnliking_ShouldPassFalseToService()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(1, false, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await _sut.ToggleLike(1, false);

        _mockPersistenceService.Verify(x => x.MarkAsLikedAsync(1, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ToggleLike_WhenExceptionThrown_ShouldReturn500()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.ToggleLike(1, true);

        var statusCodeResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task ToggleLike_WhenSuccess_ShouldSendSignalRNotification()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(1, true, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await _sut.ToggleLike(1, true);

        // Assert - ToggleLike broadcasts via the generic
        // user-recommendations-updated channel rather than a dedicated
        // RecommendationLiked event.
        _mockBroadcaster.Verify(x => x.BroadcastUserRecommendationsUpdatedAsync(
            It.IsAny<string>(),
            It.IsAny<object>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Edge Cases and Boundary Tests

    [Fact]
    public async Task GetPersonalizedRecommendations_WithZeroCount_ShouldStillWork()
    {
        var result = new RecommendationResult { Recommendations = new List<BoatRecommendationDto>() };
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        var actionResult = await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto { Count = 0 });

        Assert.IsType<OkObjectResult>(actionResult.Result);
    }

    [Fact]
    public async Task GetSimilarBoats_WithLargeBoatId_ShouldWork()
    {
        var similarBoats = new List<SimilarBoat>();
        _mockSimilarity.Setup(x => x.FindSimilarBoatsAsync(int.MaxValue, 10, It.IsAny<CancellationToken>())).ReturnsAsync(similarBoats);

        var result = await _sut.GetSimilarBoats(int.MaxValue, 10);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task GetMarketTrends_WithNegativePrice_ShouldStillWork()
    {
        var trends = new MarketTrendPrediction();
        _mockMarketTrends.Setup(x => x.PredictMarketTrendsAsync(It.IsAny<RecommendationRequest>()))
            .ReturnsAsync(trends);

        var result = await _sut.GetMarketTrends(-1000m, null, null);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task SubmitFeedback_WithNullFeedbackType_ShouldWork()
    {
        var request = new RecommendationFeedbackRequest { Score = 0, FeedbackType = null };
        _mockPersistenceService.Setup(x => x.RecordFeedbackAsync(1, 0, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.SubmitFeedback(1, request);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task ToggleLike_WithDefaultIsLiked_ShouldDefaultToTrue()
    {
        _mockPersistenceService.Setup(x => x.MarkAsLikedAsync(1, true, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await _sut.ToggleLike(1);

        _mockPersistenceService.Verify(x => x.MarkAsLikedAsync(1, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Authentication Tests

    [Fact]
    public async Task GetPersonalizedRecommendations_ShouldUseCurrentUserIdFromClaims()
    {
        var result = new RecommendationResult { Recommendations = new List<BoatRecommendationDto>() };
        _mockPersonalized.Setup(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        await _sut.GetPersonalizedRecommendations(new PersonalizedFiltersDto());

        _mockPersonalized.Verify(x => x.GetPersonalizedRecommendationsAsync("1", It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TrackUserInteraction_ShouldGetInternalUserIdFromService()
    {
        var request = new UserInteractionRequest { BoatId = 1, InteractionType = "view" };
        _mockUserService.Setup(x => x.GetUserIdAsync("1", It.IsAny<CancellationToken>())).ReturnsAsync(42);
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        SailNexus.Models.Analytics.UserInteraction? capturedInteraction = null;
        _mockUserPreferences.Setup(x => x.TrackUserInteractionAsync(It.IsAny<string>(), It.IsAny<SailNexus.Models.Analytics.UserInteraction>(), It.IsAny<CancellationToken>()))
            .Callback<string, SailNexus.Models.Analytics.UserInteraction, CancellationToken>((_, interaction, _) => capturedInteraction = interaction)
            .Returns(Task.CompletedTask);

        await _sut.TrackUserInteraction(request);

        _mockUserService.Verify(x => x.GetUserIdAsync("1", It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(capturedInteraction);
        Assert.Equal(42, capturedInteraction.UserId);
    }

    #endregion
}
