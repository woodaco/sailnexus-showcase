using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Concrete;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Services;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using Xunit;

namespace SailNexus.Tests.Unit.Engines;

/// <summary>
/// Unit tests for LLMEngine - pure AI processing logic that delegates to
/// ILlmGenerationClient + ILlmMarketAndValueClient (the two narrow Python-LLM
/// client interfaces split from the old god IPythonLlmClient in T-0688 Wave C).
/// Tests cover text generation, comparison analysis, candidate scoring, health checks,
/// condition analysis, market prediction, negotiation strategy, authenticity verification,
/// natural language search, and market value estimation.
/// </summary>
public class LLMEngineTests : TestBase
{
    private readonly LLMEngine _sut;
    // Generation-side calls (text, image-condition, market-prediction) — was
    // half of the old Mock<IPythonLlmClient>. Kept the original field name so
    // the rest of the file's .Setup/.Verify calls compile unchanged for
    // generation methods; market/auth/estimate methods now use _mockLlmMarket.
    private readonly Mock<ILlmGenerationClient> _mockPythonLlmClient;
    private readonly Mock<ILlmMarketAndValueClient> _mockLlmMarket;
    private readonly Mock<ILogger<LLMEngine>> _mockLogger;
    private readonly Mock<IBoatMakeProvider> _mockBoatMakeProvider;

    public LLMEngineTests()
    {
        _mockPythonLlmClient = new Mock<ILlmGenerationClient>();
        _mockLlmMarket = new Mock<ILlmMarketAndValueClient>();
        _mockLogger = CreateMockLogger<LLMEngine>();
        _mockBoatMakeProvider = new Mock<IBoatMakeProvider>();
        _mockBoatMakeProvider.Setup(p => p.GetKnownMakesAsync())
            .ReturnsAsync(new List<string> { "Catalina", "Beneteau", "Hunter", "Jeanneau", "Bavaria", "Dufour", "Hanse" });

        _sut = new LLMEngine(
            _mockPythonLlmClient.Object,
            _mockLlmMarket.Object,
            _mockLogger.Object,
            _mockBoatMakeProvider.Object);
    }

    #region Constructor Validation

    [Fact]
    public void Constructor_NullLlmGeneration_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new LLMEngine(null!, _mockLlmMarket.Object, _mockLogger.Object, _mockBoatMakeProvider.Object));
        Assert.Equal("llmGeneration", ex.ParamName);
    }

    [Fact]
    public void Constructor_NullLlmMarket_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new LLMEngine(_mockPythonLlmClient.Object, null!, _mockLogger.Object, _mockBoatMakeProvider.Object));
        Assert.Equal("llmMarket", ex.ParamName);
    }

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new LLMEngine(_mockPythonLlmClient.Object, _mockLlmMarket.Object, null!, _mockBoatMakeProvider.Object));
        Assert.Equal("logger", ex.ParamName);
    }

    [Fact]
    public void Constructor_NullBoatMakeProvider_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new LLMEngine(_mockPythonLlmClient.Object, _mockLlmMarket.Object, _mockLogger.Object, null!));
        Assert.Equal("boatMakeProvider", ex.ParamName);
    }

    #endregion

    #region GenerateTextAsync - Happy Path

    [Fact]
    public async Task GenerateTextAsync_ValidPrompt_ReturnsGeneratedText()
    {
        var expectedText = "This is an AI-generated response about sailboats.";
        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LlmGenerationResult.Ok(expectedText));

        var result = await _sut.GenerateTextAsync("Tell me about sailboats");

        Assert.Equal(expectedText, result);
    }

    [Fact]
    public async Task GenerateTextAsync_EmptyPrompt_ReturnsEmpty()
    {
        var result = await _sut.GenerateTextAsync("");

        Assert.Equal(string.Empty, result);
        _mockPythonLlmClient.Verify(
            c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateTextAsync_NullPrompt_ReturnsEmpty()
    {
        var result = await _sut.GenerateTextAsync(null!);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public async Task GenerateTextAsync_WhitespacePrompt_ReturnsEmpty()
    {
        var result = await _sut.GenerateTextAsync("   ");
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public async Task GenerateTextAsync_LlmReturnsFail_ReturnsEmpty()
    {
        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LlmGenerationResult.Fail("LLM returned empty response"));

        var result = await _sut.GenerateTextAsync("Test prompt");

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public async Task GenerateTextAsync_LlmThrowsHttpException_ReturnsEmpty()
    {
        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Service down"));

        var result = await _sut.GenerateTextAsync("Test prompt");

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public async Task GenerateTextAsync_CancellationRequested_ThrowsOperationCancelledException()
    {
        var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _sut.GenerateTextAsync("Test prompt", cancellationToken: cts.Token));
    }

    [Fact]
    public async Task GenerateTextAsync_PassesCorrectParametersToClient()
    {
        string? capturedPrompt = null;
        int capturedMaxTokens = 0;
        float capturedTemperature = 0;

        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .Callback<string, int, float, CancellationToken>((prompt, maxTokens, temp, _) =>
            {
                capturedPrompt = prompt;
                capturedMaxTokens = maxTokens;
                capturedTemperature = temp;
            })
            .ReturnsAsync(LlmGenerationResult.Ok("response"));

        await _sut.GenerateTextAsync("My prompt", maxTokens: 750, temperature: 0.5f);

        Assert.Equal("My prompt", capturedPrompt);
        Assert.Equal(750, capturedMaxTokens);
        Assert.Equal(0.5f, capturedTemperature);
    }

    #endregion

    #region ScoreAndRankCandidatesAsync

    [Fact]
    public async Task ScoreAndRankCandidatesAsync_ValidCandidates_ReturnsRankedList()
    {
        var candidates = new List<BoatListing>
        {
            CreateTestBoatListing(1, 80000, 2020, 35, "Catalina", "355"),
            CreateTestBoatListing(2, 120000, 2018, 40, "Beneteau", "Oceanis 40"),
            CreateTestBoatListing(3, 60000, 2015, 30, "Hunter", "31")
        };
        var request = new RecommendationRequest
        {
            MinPrice = 50000,
            MaxPrice = 150000,
            MaxResults = 2,
            PreferredMakes = new List<string> { "Catalina" },
            PreferredLocations = new List<string>(),
            BoatTypes = new List<string>(),
            RequiredFeatures = new List<string>()
        };
        var preferences = new UserPreferences { UserId = 1 };

        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LlmGenerationResult.Ok("Recommend Catalina for cruising comfort, 30 to 40 feet ideal."));

        var result = await _sut.ScoreAndRankCandidatesAsync(candidates, request, preferences);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task ScoreAndRankCandidatesAsync_NullCandidates_ReturnsEmptyList()
    {
        // The guard `candidateBoats == null || !candidateBoats.Any()` catches null
        // and returns an empty list
        var request = new RecommendationRequest
        {
            MaxResults = 5,
            PreferredMakes = new List<string>(),
            PreferredLocations = new List<string>(),
            BoatTypes = new List<string>(),
            RequiredFeatures = new List<string>()
        };
        var preferences = new UserPreferences { UserId = 1 };

        var result = await _sut.ScoreAndRankCandidatesAsync(null!, request, preferences);

        Assert.NotNull(result);
        Assert.Empty(result);
        _mockPythonLlmClient.Verify(
            c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ScoreAndRankCandidatesAsync_EmptyCandidates_ReturnsEmptyList()
    {
        var request = new RecommendationRequest
        {
            MaxResults = 5,
            PreferredMakes = new List<string>(),
            PreferredLocations = new List<string>(),
            BoatTypes = new List<string>(),
            RequiredFeatures = new List<string>()
        };
        var preferences = new UserPreferences { UserId = 1 };

        var result = await _sut.ScoreAndRankCandidatesAsync(new List<BoatListing>(), request, preferences);

        Assert.NotNull(result);
        Assert.Empty(result);
        _mockPythonLlmClient.Verify(
            c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ScoreAndRankCandidatesAsync_LlmThrows_ReturnsFallbackUnscoredList()
    {
        var candidates = new List<BoatListing>
        {
            CreateTestBoatListing(1, 80000, 2020, 35),
            CreateTestBoatListing(2, 120000, 2018, 40),
            CreateTestBoatListing(3, 60000, 2015, 30)
        };
        var request = new RecommendationRequest
        {
            MaxResults = 2,
            PreferredMakes = new List<string>(),
            PreferredLocations = new List<string>(),
            BoatTypes = new List<string>(),
            RequiredFeatures = new List<string>()
        };
        var preferences = new UserPreferences { UserId = 1 };

        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM service unavailable"));

        var result = await _sut.ScoreAndRankCandidatesAsync(candidates, request, preferences);

        // Assert - Falls back to returning first MaxResults candidates
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.All(result, boat => Assert.NotNull(boat));
    }

    [Fact]
    public async Task ScoreAndRankCandidatesAsync_PreferredMakeBoost_RanksPreferredMakeHigher()
    {
        var candidates = new List<BoatListing>
        {
            CreateTestBoatListing(1, 80000, 2020, 35, "Generic", "Basic"),
            CreateTestBoatListing(2, 80000, 2020, 35, "Catalina", "355")
        };
        var request = new RecommendationRequest
        {
            MinPrice = 50000,
            MaxPrice = 150000,
            MaxResults = 2,
            PreferredMakes = new List<string> { "Catalina" },
            PreferredLocations = new List<string>(),
            BoatTypes = new List<string>(),
            RequiredFeatures = new List<string>()
        };
        var preferences = new UserPreferences { UserId = 1 };

        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(LlmGenerationResult.Ok("General sailing recommendation."));

        var result = await _sut.ScoreAndRankCandidatesAsync(candidates, request, preferences);

        // Assert - Catalina boat should rank first due to preferred make bonus (+15)
        Assert.Equal(2, result.First().Id);
    }

    #endregion

    #region AnalyzeBoatConditionFromImagesAsync

    // The LLMEngine now delegates to ILlmGenerationClient.AnalyzeBoatConditionFromImagesAsync,
    // which hits the tool-enabled Python endpoint. These tests verify the engine is
    // a transparent pass-through (plus the input-guard clause).

    [Fact]
    public async Task AnalyzeBoatConditionFromImagesAsync_WithImagesAndDescription_DelegatesToClient()
    {
        var imageUrls = new List<string> { "https://example.com/hull.jpg", "https://example.com/deck.jpg" };
        var description = "2020 Catalina 355 in good condition with hull, deck, and engine maintenance.";
        var clientResponse = new BoatConditionAnalysis
        {
            OverallCondition = "Good",
            ConditionScore = 85,
            ConfidenceScore = 75,
            RedFlags = new List<string> { "Engine service recommended per owner forum reports" }
        };
        _mockPythonLlmClient
            .Setup(c => c.AnalyzeBoatConditionFromImagesAsync(It.IsAny<List<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.AnalyzeBoatConditionFromImagesAsync(imageUrls, description);

        // Assert — engine returns the client's DTO unchanged
        Assert.NotNull(result);
        Assert.Same(clientResponse, result);
        Assert.Equal("Good", result.OverallCondition);
        Assert.Equal(85, result.ConditionScore);
        Assert.Equal(75, result.ConfidenceScore);
        Assert.Contains(result.RedFlags, rf => rf.Contains("forum"));
        _mockPythonLlmClient.Verify(
            c => c.AnalyzeBoatConditionFromImagesAsync(imageUrls, description, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AnalyzeBoatConditionFromImagesAsync_NullImagesAndEmptyDescription_Throws()
    {
        // Guard: (imageUrls == null || !imageUrls.Any()) && string.IsNullOrWhiteSpace(description)
        // throws InvalidOperationException — there is nothing to analyze.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.AnalyzeBoatConditionFromImagesAsync(null!, ""));

        _mockPythonLlmClient.Verify(
            c => c.AnalyzeBoatConditionFromImagesAsync(It.IsAny<List<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AnalyzeBoatConditionFromImagesAsync_EmptyImagesAndWhitespaceDescription_Throws()
    {
        // Same guard clause: empty list + whitespace description throws.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.AnalyzeBoatConditionFromImagesAsync(new List<string>(), "   "));

        _mockPythonLlmClient.Verify(
            c => c.AnalyzeBoatConditionFromImagesAsync(It.IsAny<List<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task AnalyzeBoatConditionFromImagesAsync_ClientThrows_PropagatesException()
    {
        var imageUrls = new List<string> { "https://example.com/boat.jpg" };
        _mockPythonLlmClient
            .Setup(c => c.AnalyzeBoatConditionFromImagesAsync(It.IsAny<List<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service timeout"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.AnalyzeBoatConditionFromImagesAsync(imageUrls, "Some description"));
    }

    [Fact]
    public async Task AnalyzeBoatConditionFromImagesAsync_ExcellentResult_PassesThroughUnchanged()
    {
        var clientResponse = new BoatConditionAnalysis
        {
            OverallCondition = "Excellent",
            ConditionScore = 95,
            ConfidenceScore = 90
        };
        _mockPythonLlmClient
            .Setup(c => c.AnalyzeBoatConditionFromImagesAsync(It.IsAny<List<string>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.AnalyzeBoatConditionFromImagesAsync(
            new List<string> { "https://example.com/img.jpg" }, "Beautiful boat");

        // Assert — the engine is a transparent pass-through
        Assert.Equal("Excellent", result.OverallCondition);
        Assert.Equal(95, result.ConditionScore);
        Assert.Equal(90, result.ConfidenceScore);
    }

    #endregion

    #region GenerateMarketPredictionAsync

    // The LLMEngine now delegates to ILlmGenerationClient.GenerateMarketPredictionAsync.

    [Fact]
    public async Task GenerateMarketPredictionAsync_ValidInput_DelegatesToClient()
    {
        var clientResponse = new MarketPredictionAnalysis
        {
            CurrentMarketValue = 150000m,
            MarketTrend = "Stable",
            Confidence = 75,
            PredictedValue6Months = 150000m,
            PredictedValue1Year = 150000m,
        };
        _mockPythonLlmClient
            .Setup(c => c.GenerateMarketPredictionAsync("Catalina", "355", 2020, 150000m, It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.GenerateMarketPredictionAsync("Catalina", "355", 2020, 150000m);

        // Assert — pass-through
        Assert.NotNull(result);
        Assert.Same(clientResponse, result);
        Assert.Equal(150000m, result.CurrentMarketValue);
        Assert.Equal("Stable", result.MarketTrend);
        Assert.Equal(75, result.Confidence);
        Assert.Equal(150000m, result.PredictedValue6Months);
        Assert.Equal(150000m, result.PredictedValue1Year);
        _mockPythonLlmClient.Verify(
            c => c.GenerateMarketPredictionAsync("Catalina", "355", 2020, 150000m, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GenerateMarketPredictionAsync_RisingTrend_PassesThroughUnchanged()
    {
        var clientResponse = new MarketPredictionAnalysis
        {
            CurrentMarketValue = 200000m,
            MarketTrend = "Rising",
            Confidence = 70,
            PredictedValue6Months = 206000m,
            PredictedValue1Year = 212000m,
        };
        _mockPythonLlmClient
            .Setup(c => c.GenerateMarketPredictionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.GenerateMarketPredictionAsync("Beneteau", "Oceanis 38", 2019, 200000m);

        // Assert — the engine returns whatever the client returned
        Assert.Equal("Rising", result.MarketTrend);
        Assert.True(
            result.PredictedValue6Months > result.CurrentMarketValue,
            $"6-month prediction ({result.PredictedValue6Months}) should exceed current value ({result.CurrentMarketValue}) for a Rising trend");
        Assert.True(
            result.PredictedValue1Year > result.PredictedValue6Months,
            $"1-year prediction ({result.PredictedValue1Year}) should exceed 6-month prediction ({result.PredictedValue6Months}) for a Rising trend");
    }

    [Fact]
    public async Task GenerateMarketPredictionAsync_ClientThrows_PropagatesException()
    {
        _mockPythonLlmClient
            .Setup(c => c.GenerateMarketPredictionAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM failure"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.GenerateMarketPredictionAsync("Hunter", "31", 2015, 75000m));
    }

    #endregion

    #region GenerateNegotiationStrategyAsync

    // The LLMEngine now delegates to ILlmMarketAndValueClient.GenerateNegotiationStrategyAsync
    // (the market-and-value slice of the old god IPythonLlmClient, T-0688 Wave C).

    [Fact]
    public async Task GenerateNegotiationStrategyAsync_ValidBoat_DelegatesToClient()
    {
        var boat = CreateTestBoatListing(1, 150000, 2020, 38, "Catalina", "355");
        var clientResponse = new NegotiationStrategy
        {
            TargetPrice = 130000m,
            Strategy = new NegotiationApproachDetail
            {
                ApproachType = "Collaborative",
                WalkAwayPrice = 142000m,
                OpeningOffer = 125000m,
            },
            Tactics = new NegotiationTacticsDetail
            {
                KeyTalkingPoints = new List<TalkingPoint>
                {
                    new() { Point = "Independent survey recommended" },
                    new() { Point = "Comparable listings average $135k" },
                },
            },
            ExpectedOutcome = new NegotiationExpectedOutcome { SuccessProbability = 70 },
        };
        _mockLlmMarket
            .Setup(c => c.GenerateNegotiationStrategyAsync(boat, 140000m, It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.GenerateNegotiationStrategyAsync(boat, 140000m);

        // Assert — pass-through
        Assert.NotNull(result);
        Assert.Same(clientResponse, result);
        Assert.Equal(130000m, result.TargetPrice);
        Assert.Equal("Collaborative", result.Strategy.ApproachType);
        Assert.Equal(2, result.Tactics.KeyTalkingPoints.Count);
        Assert.Equal(70, result.ExpectedOutcome.SuccessProbability);
        _mockLlmMarket.Verify(
            c => c.GenerateNegotiationStrategyAsync(boat, 140000m, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GenerateNegotiationStrategyAsync_ClientThrows_PropagatesException()
    {
        var boat = CreateTestBoatListing(1, 200000, 2018, 42, "Jeanneau", "Sun Odyssey 440");
        _mockLlmMarket
            .Setup(c => c.GenerateNegotiationStrategyAsync(It.IsAny<BoatListing>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Connection timeout"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.GenerateNegotiationStrategyAsync(boat, 180000m));
    }

    #endregion

    #region VerifyListingAuthenticityAsync

    // The LLMEngine now delegates to ILlmMarketAndValueClient.VerifyListingAuthenticityAsync
    // (the market-and-value slice of the old god IPythonLlmClient, T-0688 Wave C).

    [Fact]
    public async Task VerifyListingAuthenticityAsync_ValidListing_DelegatesToClient()
    {
        var boat = CreateTestBoatListing(1, 100000, 2020, 35, "Catalina", "355");
        var clientResponse = new ListingAuthenticityScore
        {
            AuthenticityScore = 90,
            Confidence = 80,
            OverallAssessment = "Likely authentic",
            RiskLevel = "Low",
            RedFlags = new List<SimpleRedFlag>(),
            Recommendations = new List<SimpleRecommendation>
            {
                new() { Action = "Verify title", Description = "Request title documentation" }
            },
        };
        _mockLlmMarket
            .Setup(c => c.VerifyListingAuthenticityAsync(boat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.VerifyListingAuthenticityAsync(boat);

        // Assert — pass-through
        Assert.NotNull(result);
        Assert.Same(clientResponse, result);
        Assert.Equal(90, result.AuthenticityScore);
        Assert.Equal(80, result.Confidence);
        Assert.Equal("Low", result.RiskLevel);
        Assert.Single(result.Recommendations);
        _mockLlmMarket.Verify(c => c.VerifyListingAuthenticityAsync(boat, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VerifyListingAuthenticityAsync_ClientThrows_PropagatesException()
    {
        var boat = CreateTestBoatListing(1, 100000, 2020, 35);
        _mockLlmMarket
            .Setup(c => c.VerifyListingAuthenticityAsync(It.IsAny<BoatListing>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.VerifyListingAuthenticityAsync(boat));
    }

    #endregion

    #region ProcessNaturalLanguageSearchAsync

    [Fact]
    public async Task ProcessNaturalLanguageSearchAsync_ValidQuery_ReturnsResult()
    {
        var query = "Looking for a 35-40 foot Catalina under $100k near San Diego";
        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), 500, 0.2f, It.IsAny<CancellationToken>()))
            .ReturnsAsync(LlmGenerationResult.Ok("Boat type: sailboat, size: 35-40 ft, make: Catalina, budget: under $100k, location: San Diego"));

        var result = await _sut.ProcessNaturalLanguageSearchAsync(query, userId: 1);

        Assert.NotNull(result);
        Assert.Equal(query, result.OriginalQuery);
        // ExtractConfidenceFromResponse finds no confidence pattern in the LLM response,
        // so it returns the default of 50
        Assert.Equal(50, result.Confidence);
        Assert.NotNull(result.ExtractedFilters);
        Assert.NotNull(result.SearchIntent);
        Assert.Equal("boat_search", result.SearchIntent.PrimaryGoal);
    }

    [Fact]
    public async Task ProcessNaturalLanguageSearchAsync_EmptyQuery_ReturnsZeroConfidence()
    {
        var result = await _sut.ProcessNaturalLanguageSearchAsync("", userId: 1);

        Assert.Equal("", result.OriginalQuery);
        Assert.Equal(0, result.Confidence);
        Assert.NotNull(result.ExtractedFilters);
        _mockPythonLlmClient.Verify(
            c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessNaturalLanguageSearchAsync_NullQuery_ReturnsZeroConfidence()
    {
        var result = await _sut.ProcessNaturalLanguageSearchAsync(null!, userId: 1);

        Assert.Equal(0, result.Confidence);
    }

    [Fact]
    public async Task ProcessNaturalLanguageSearchAsync_LlmThrows_ReturnsErrorResult()
    {
        _mockPythonLlmClient
            .Setup(c => c.GenerateTextAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM error"));

        var result = await _sut.ProcessNaturalLanguageSearchAsync("Find a boat", userId: 42);

        Assert.Equal("Find a boat", result.OriginalQuery);
        Assert.Equal(0, result.Confidence);
        Assert.Equal("Error processing query", result.SearchIntent.PrimaryGoal);
    }

    #endregion

    #region EstimateMarketValueAsync

    // The LLMEngine now delegates to ILlmMarketAndValueClient.EstimateMarketValueAsync
    // (the market-and-value slice of the old god IPythonLlmClient, T-0688 Wave C).

    [Fact]
    public async Task EstimateMarketValueAsync_WithComparables_DelegatesToClient()
    {
        var boat = CreateTestBoatListing(1, 100000, 2020, 35);
        var comparables = new List<BoatListing>
        {
            CreateTestBoatListing(2, 95000, 2019, 34),
            CreateTestBoatListing(3, 105000, 2021, 36)
        };
        var clientResponse = new MarketValueEstimateResult
        {
            EstimatedValue = 98000m,
            IsEstimated = false,
        };
        _mockLlmMarket
            .Setup(c => c.EstimateMarketValueAsync(boat, comparables, It.IsAny<CancellationToken>()))
            .ReturnsAsync(clientResponse);

        var result = await _sut.EstimateMarketValueAsync(boat, comparables);

        // Assert — pass-through
        Assert.Equal(98000m, result.EstimatedValue);
        Assert.False(
            result.IsEstimated,
            "Result must preserve client's IsEstimated=false flag (i.e. value came from LLM, not a fallback)");
        _mockLlmMarket.Verify(c => c.EstimateMarketValueAsync(boat, comparables, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EstimateMarketValueAsync_NoComparables_ReturnsFallbackPrice()
    {
        var boat = CreateTestBoatListing(1, 100000, 2020, 35);

        var result = await _sut.EstimateMarketValueAsync(boat, null!);

        // Assert - Fallback is boat.Price * 0.95, client never called
        Assert.Equal(95000m, result.EstimatedValue);
        Assert.True(
            result.IsEstimated,
            "Result must be marked IsEstimated=true when no comparables are supplied (fallback path)");
        _mockLlmMarket.Verify(
            c => c.EstimateMarketValueAsync(It.IsAny<BoatListing>(), It.IsAny<List<BoatListing>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EstimateMarketValueAsync_EmptyComparables_ReturnsFallbackPrice()
    {
        var boat = CreateTestBoatListing(1, 200000, 2018, 42);

        var result = await _sut.EstimateMarketValueAsync(boat, new List<BoatListing>());

        // Assert - Fallback: boat.Price * 0.95, client never called
        Assert.Equal(190000m, result.EstimatedValue);
        Assert.True(
            result.IsEstimated,
            "Result must be marked IsEstimated=true when comparables list is empty (fallback path)");
        _mockLlmMarket.Verify(
            c => c.EstimateMarketValueAsync(It.IsAny<BoatListing>(), It.IsAny<List<BoatListing>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EstimateMarketValueAsync_ClientThrows_ReturnsFallbackComparableAverage()
    {
        var boat = CreateTestBoatListing(1, 100000, 2020, 35);
        var comparables = new List<BoatListing>
        {
            CreateTestBoatListing(2, 90000, 2019, 34),
            CreateTestBoatListing(3, 110000, 2021, 36)
        };
        _mockLlmMarket
            .Setup(c => c.EstimateMarketValueAsync(It.IsAny<BoatListing>(), It.IsAny<List<BoatListing>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM timeout"));

        var result = await _sut.EstimateMarketValueAsync(boat, comparables);

        // Assert - Fallback to average of comparables: (90000 + 110000) / 2 = 100000
        Assert.Equal(100000m, result.EstimatedValue);
        Assert.True(
            result.IsEstimated,
            "Result must be marked IsEstimated=true when client throws and engine falls back to comparables average");
    }

    #endregion

    #region Helper Methods

    private BoatListing CreateTestBoatListing(
        int id,
        decimal price,
        int year,
        decimal lengthOverall,
        string make = "TestMake",
        string model = "TestModel")
    {
        return new BoatListing
        {
            Id = id,
            Title = $"{year} {make} {model}",
            SourceUrl = $"https://example.com/boat/{id}",
            Source = "Test",
            Make = make,
            Model = model,
            Year = year,
            Price = price,
            LengthOverall = lengthOverall,
            City = "San Diego",
            State = "CA",
            Country = "US",
            IsActive = true
        };
    }

    #endregion
}
