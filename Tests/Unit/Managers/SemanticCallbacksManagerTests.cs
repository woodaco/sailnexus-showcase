using Moq;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="SemanticCallbacksManager"/> (T-0688 split
/// from the SemanticIntelligenceManager god-class). Covers worker → master
/// callback ingestion + the three completion events.
/// </summary>
public class SemanticCallbacksManagerTests : TestBase
{
    private readonly Mock<IAnalysisResultService> _mockAnalysisResults = new();
    private readonly Mock<IMarketIntelligenceResultService> _mockMarketIntelligence = new();
    private readonly Mock<IRecommendationResultService> _mockRecommendationResults = new();
    private readonly Mock<IAdaptiveLearningResultService> _mockLearningResults = new();
    private readonly Mock<ISemanticResultPersistence> _mockPersistence = new();
    private readonly Mock<ILogger<SemanticCallbacksManager>> _mockLogger;
    private readonly SemanticCallbacksManager _sut;

    public SemanticCallbacksManagerTests()
    {
        _mockLogger = CreateMockLogger<SemanticCallbacksManager>();

        _sut = new SemanticCallbacksManager(
            _mockAnalysisResults.Object,
            _mockMarketIntelligence.Object,
            _mockRecommendationResults.Object,
            _mockLearningResults.Object,
            _mockPersistence.Object,
            _mockLogger.Object);
    }

    [Fact]
    public async Task ProcessSemanticAnalysisCallbackAsync_WithValidCallback_ShouldProcessSuccessfully()
    {
        var request = new SemanticAnalysisCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            AnalysisResults = new AnalysisResults
            {
                AnalysisId = "clustering_100",
                ConfidenceScore = 0.95m,
                ProcessingTimeMs = 1500,
                ComponentsUsed = new List<string> { "clustering-engine", "vector-db" },
                InsightsSummary = "Found 5 distinct clusters"
            }
        };

        _mockAnalysisResults.Setup(x => x.CreateAnalysisResultAsync(It.IsAny<SemanticAnalysisResult>()))
            .ReturnsAsync(new SemanticAnalysisResultDto { Id = 1 });

        var result = await _sut.ProcessSemanticAnalysisCallbackAsync(request);

        Assert.True(result);
        _mockAnalysisResults.Verify(x => x.CreateAnalysisResultAsync(It.Is<SemanticAnalysisResult>(r => r.ScraperRunId == 100 && r.AnalysisId == "clustering_100")), Times.Once);
    }

    [Fact]
    public async Task ProcessSemanticAnalysisCallbackAsync_WhenServiceThrows_ShouldReturnFalse()
    {
        var request = new SemanticAnalysisCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            AnalysisResults = new AnalysisResults { AnalysisId = "clustering_100" }
        };

        _mockAnalysisResults.Setup(x => x.CreateAnalysisResultAsync(It.IsAny<SemanticAnalysisResult>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ProcessSemanticAnalysisCallbackAsync(request);

        Assert.False(result);
    }

    [Fact]
    public async Task ProcessMarketIntelligenceCallbackAsync_WithValidCallback_ShouldProcessSuccessfully()
    {
        var request = new MarketIntelligenceCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            IntelligenceResults = new IntelligenceResults
            {
                AnalysisId = "market_100",
                ConfidenceScore = 0.88m,
                ProcessingTimeMs = 2500,
                TotalItemsAnalyzed = 150
            }
        };

        _mockMarketIntelligence.Setup(x => x.CreateMarketIntelligenceResultAsync(It.IsAny<MarketIntelligenceResult>()))
            .ReturnsAsync(new MarketIntelligenceResultDto { Id = 1 });

        var result = await _sut.ProcessMarketIntelligenceCallbackAsync(request);

        Assert.True(result);
        _mockMarketIntelligence.Verify(x => x.CreateMarketIntelligenceResultAsync(It.Is<MarketIntelligenceResult>(r => r.ScraperRunId == 100 && r.AnalysisId == "market_100")), Times.Once);
    }

    [Fact]
    public async Task ProcessMarketIntelligenceCallbackAsync_WhenServiceThrows_ShouldReturnFalse()
    {
        var request = new MarketIntelligenceCallbackRequest { RunId = 100, ScraperId = 1 };

        _mockMarketIntelligence.Setup(x => x.CreateMarketIntelligenceResultAsync(It.IsAny<MarketIntelligenceResult>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ProcessMarketIntelligenceCallbackAsync(request);

        Assert.False(result);
    }

    [Fact]
    public async Task ProcessRecommendationsCallbackAsync_WithValidCallback_ShouldProcessSuccessfully()
    {
        var request = new RecommendationsCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            Recommendations = new RecommendationsResults
            {
                AnalysisId = "rec_100",
                ConfidenceScore = 0.92m,
                ProcessingTimeMs = 1800,
                Recommendations = new RecommendationsData
                {
                    TotalRecommendations = 10,
                    RecommendationType = "Personalized",
                    Explanation = "Based on user preferences"
                }
            }
        };

        _mockRecommendationResults.Setup(x => x.CreateRecommendationResultAsync(It.IsAny<SemanticRecommendationResult>()))
            .ReturnsAsync(new SemanticRecommendationResultDto { Id = 1 });

        var result = await _sut.ProcessRecommendationsCallbackAsync(request);

        Assert.True(result);
        _mockRecommendationResults.Verify(x => x.CreateRecommendationResultAsync(It.Is<SemanticRecommendationResult>(r => r.ScraperRunId == 100 && r.AnalysisId == "rec_100")), Times.Once);
    }

    [Fact]
    public async Task ProcessRecommendationsCallbackAsync_WhenServiceThrows_ShouldReturnFalse()
    {
        var request = new RecommendationsCallbackRequest { RunId = 100, ScraperId = 1 };

        _mockRecommendationResults.Setup(x => x.CreateRecommendationResultAsync(It.IsAny<SemanticRecommendationResult>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ProcessRecommendationsCallbackAsync(request);

        Assert.False(result);
    }

    [Fact]
    public async Task ProcessLearningFeedbackCallbackAsync_WithValidCallback_ShouldProcessSuccessfully()
    {
        var request = new LearningFeedbackCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            Adaptations = new AdaptationsResults
            {
                LearningEventId = "learn_100",
                ProcessingTimeMs = 3000,
                Success = true,
                Adaptations = new AdaptationsData
                {
                    LearningValue = 0.85m,
                    NewRulesCreated = 3,
                    AdaptationsApplied = 5,
                    PerformanceImprovement = 0.12m,
                    PatternsDiscovered = 2,
                    ModelUpdates = 1,
                    LearningMode = "online"
                }
            }
        };

        _mockLearningResults.Setup(x => x.CreateLearningResultAsync(It.IsAny<AdaptiveLearningResult>()))
            .ReturnsAsync(new AdaptiveLearningResultDto { Id = 1 });

        var result = await _sut.ProcessLearningFeedbackCallbackAsync(request);

        Assert.True(result);
        _mockLearningResults.Verify(x => x.CreateLearningResultAsync(It.Is<AdaptiveLearningResult>(r => r.ScraperRunId == 100)), Times.Once);
    }

    [Fact]
    public async Task ProcessLearningFeedbackCallbackAsync_WhenServiceThrows_ShouldReturnFalse()
    {
        var request = new LearningFeedbackCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            Adaptations = new AdaptationsResults
            {
                Adaptations = new AdaptationsData()
            }
        };

        _mockLearningResults.Setup(x => x.CreateLearningResultAsync(It.IsAny<AdaptiveLearningResult>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ProcessLearningFeedbackCallbackAsync(request);

        Assert.False(result);
    }

    [Fact]
    public async Task ProcessSemanticAnalysisCallbackAsync_ShouldFireAnalysisCompletedEvent()
    {
        var eventFired = false;
        var request = new SemanticAnalysisCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            AnalysisResults = new AnalysisResults { AnalysisId = "clustering_100", ConfidenceScore = 0.95m }
        };

        _mockAnalysisResults.Setup(x => x.CreateAnalysisResultAsync(It.IsAny<SemanticAnalysisResult>()))
            .ReturnsAsync(new SemanticAnalysisResultDto { Id = 1 });

        _sut.AnalysisCompleted += (sender, args) => eventFired = true;

        await _sut.ProcessSemanticAnalysisCallbackAsync(request);

        Assert.True(eventFired);
    }

    [Fact]
    public async Task ProcessSemanticAnalysisCallbackAsync_WhenFails_ShouldFireAnalysisFailedEvent()
    {
        var eventFired = false;
        var request = new SemanticAnalysisCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            AnalysisResults = new AnalysisResults { AnalysisId = "test_100" }
        };

        _mockAnalysisResults.Setup(x => x.CreateAnalysisResultAsync(It.IsAny<SemanticAnalysisResult>()))
            .ThrowsAsync(new Exception("Test error"));

        _sut.AnalysisFailed += (sender, args) => eventFired = true;

        await _sut.ProcessSemanticAnalysisCallbackAsync(request);

        Assert.True(eventFired);
    }

    [Fact]
    public async Task ProcessLearningFeedbackCallbackAsync_ShouldFireLearningEvent()
    {
        var eventFired = false;
        var request = new LearningFeedbackCallbackRequest
        {
            RunId = 100,
            ScraperId = 1,
            Adaptations = new AdaptationsResults
            {
                LearningEventId = "learn_100",
                Success = true,
                Adaptations = new AdaptationsData { LearningValue = 0.85m }
            }
        };

        _mockLearningResults.Setup(x => x.CreateLearningResultAsync(It.IsAny<AdaptiveLearningResult>()))
            .ReturnsAsync(new AdaptiveLearningResultDto { Id = 1 });

        _sut.LearningEventOccurred += (sender, args) => eventFired = true;

        await _sut.ProcessLearningFeedbackCallbackAsync(request);

        Assert.True(eventFired);
    }
}
