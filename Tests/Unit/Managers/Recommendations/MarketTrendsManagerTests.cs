using Moq;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Concrete.Recommendations;
using SailNexus.Services.Integration;
using Xunit;

namespace SailNexus.Tests.Unit.Managers.Recommendations;

/// <summary>
/// Unit tests for MarketTrendsManager — the slice of the former
/// RecommendationManager god-class that owns LLM-narrated market-trend
/// prediction and seasonal insights.
///
/// Migrated from the legacy RecommendationManagerTests during T-0688 Wave E.
/// </summary>
public class MarketTrendsManagerTests : TestBase
{
    private readonly Mock<ILlmGenerationClient> _mockLlmClient;
    private readonly RecommendationSeasonalHelpers _seasonalHelpers;
    private readonly Mock<ILogger<MarketTrendsManager>> _mockLogger;
    private readonly MarketTrendsManager _sut;

    public MarketTrendsManagerTests()
    {
        _mockLlmClient = new Mock<ILlmGenerationClient>();
        _seasonalHelpers = new RecommendationSeasonalHelpers(DbContext, CreateMockLogger<RecommendationSeasonalHelpers>().Object);
        _mockLogger = CreateMockLogger<MarketTrendsManager>();

        _sut = new MarketTrendsManager(_mockLlmClient.Object, _seasonalHelpers, _mockLogger.Object);
    }

    [Fact]
    public async Task PredictMarketTrendsAsync_WithValidRequest_ShouldReturnPrediction()
    {
        var request = CreateTestRecommendationRequest();
        await SeedTestBoatListingsAsync();

        _mockLlmClient.Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SailNexus.DTOs.Common.LlmGenerationResult.Ok(@"{""trend"": ""upward"", ""confidence"": 0.75}"));

        var result = await _sut.PredictMarketTrendsAsync(request);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task PredictMarketTrendsAsync_WhenLLMServiceFails_ShouldThrowException()
    {
        var request = CreateTestRecommendationRequest();

        _mockLlmClient.Setup(x => x.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("LLM service unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.PredictMarketTrendsAsync(request));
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
