using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.DTOs.Semantic;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for SemanticAnalysisTriggerJob
/// </summary>
public class SemanticAnalysisTriggerJobTests : TestBase
{
    private readonly Mock<ISemanticAnalysisOrchestrator> _mockOrchestrator;
    private readonly Mock<IPythonSemanticHealthManager> _mockHealth;
    private readonly Mock<IScraperRunRepository> _mockRunRepo;
    private readonly Mock<IScraperConfigurationRepository> _mockScraperRepo;
    private readonly Mock<IHubContext<ScraperHub>> _mockHubContext;
    private readonly Mock<ILogger<SemanticAnalysisTriggerJob>> _mockLogger;
    private readonly Mock<IServiceDiscoveryService> _mockServiceDiscovery;
    private readonly SemanticAnalysisTriggerJob _sut;

    public SemanticAnalysisTriggerJobTests()
    {
        _mockOrchestrator = new Mock<ISemanticAnalysisOrchestrator>();
        _mockHealth = new Mock<IPythonSemanticHealthManager>();
        _mockRunRepo = new Mock<IScraperRunRepository>();
        _mockScraperRepo = new Mock<IScraperConfigurationRepository>();
        _mockHubContext = MockHelpers.CreateHubContext<ScraperHub>();
        _mockLogger = CreateMockLogger<SemanticAnalysisTriggerJob>();
        _mockServiceDiscovery = new Mock<IServiceDiscoveryService>();
        _mockServiceDiscovery
            .Setup(s => s.IsServiceReadyCached("python-scraper"))
            .Returns(true);

        _sut = new SemanticAnalysisTriggerJob(
            _mockOrchestrator.Object,
            _mockHealth.Object,
            _mockRunRepo.Object,
            _mockScraperRepo.Object,
            DbContext,
            _mockHubContext.Object,
            _mockLogger.Object,
            _mockServiceDiscovery.Object
        );
    }

    #region TriggerPostScraperAnalysisAsync Tests

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenRunNotFound_ShouldReturnEarly()
    {
        _mockRunRepo.Setup(x => x.GetByIdAsync(999, It.IsAny<CancellationToken>())).ReturnsAsync((ScraperRun?)null);

        await _sut.TriggerPostScraperAnalysisAsync(999, 1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Scraper run 999 not found");
        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenRunNotCompleted_ShouldReturnEarly()
    {
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Running);
        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);

        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "has status Running, expected Completed");
        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenScraperConfigNotFound_ShouldReturnEarly()
    {
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((ScraperConfiguration?)null);

        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Scraper configuration 1 not found");
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenNoBoatListings_ShouldReturnEarly()
    {
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        var config = TestFixtures.CreateTestScraperConfiguration(1, "Test Scraper");

        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(config);
        // No boat listings in database

        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "No boat listings found");
        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WithBoatListings_ShouldTriggerAnalysis()
    {
        // Arrange
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        run.ItemsProcessed = 10;
        run.ItemsUpdated = 5;

        var config = TestFixtures.CreateTestScraperConfiguration(1, "Test Scraper");

        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(config);

        // Add boat listings
        var boats = TestFixtures.CreateTestBoatListings(5);
        foreach (var boat in boats)
        {
            boat.Source = config.Name;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TriggerSemanticAnalysisResponse
            {
                Success = true,
                Message = "Analysis triggered",
                TriggeredAnalyses = new List<string> { "clustering", "market-analysis" },
                FailedAnalyses = new List<string>()
            });

        // Act
        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        // Assert
        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.Is<TriggerSemanticAnalysisRequest>(r =>
                r.ScraperId == 1 &&
                r.ScraperRunId == 1 &&
                r.AnalysisTypes.Contains("clustering") &&
                r.AnalysisTypes.Contains("market-analysis")), It.IsAny<CancellationToken>()),
            Times.Once);
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Successfully triggered semantic analysis");
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenAnalysisFails_ShouldLogWarning()
    {
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        var config = TestFixtures.CreateTestScraperConfiguration(1, "Test Scraper");

        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(config);

        var boats = TestFixtures.CreateTestBoatListings(3);
        foreach (var boat in boats)
        {
            boat.Source = config.Name;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TriggerSemanticAnalysisResponse
            {
                Success = false,
                Message = "Python service unavailable",
                TriggeredAnalyses = new List<string>(),
                FailedAnalyses = new List<string> { "clustering", "market-analysis" }
            });

        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "Failed to trigger semantic analysis");
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_WhenManagerThrows_ShouldRethrow()
    {
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        var config = TestFixtures.CreateTestScraperConfiguration(1, "Test Scraper");

        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(config);

        var boats = TestFixtures.CreateTestBoatListings(3);
        foreach (var boat in boats)
        {
            boat.Source = config.Name;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        await Assert.ThrowsAsync<Exception>(() => _sut.TriggerPostScraperAnalysisAsync(1, 1));
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Error triggering semantic analysis");
    }

    [Fact]
    public async Task TriggerPostScraperAnalysisAsync_ShouldNotifyViaSignalR()
    {
        // Arrange
        var run = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        var config = TestFixtures.CreateTestScraperConfiguration(1, "Test Scraper");

        _mockRunRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        _mockScraperRepo.Setup(x => x.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(config);

        var boats = TestFixtures.CreateTestBoatListings(3);
        foreach (var boat in boats)
        {
            boat.Source = config.Name;
        }
        await DbContext.BoatListings.AddRangeAsync(boats);
        await DbContext.SaveChangesAsync();

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TriggerSemanticAnalysisResponse
            {
                Success = true,
                Message = "Analysis triggered",
                TriggeredAnalyses = new List<string> { "clustering" },
                FailedAnalyses = new List<string>()
            });

        // Act
        await _sut.TriggerPostScraperAnalysisAsync(1, 1);

        // Assert
        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "SemanticAnalysisStarted",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "SemanticAnalysisTriggered",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion

    #region TriggerGlobalMarketAnalysisAsync Tests

    [Fact]
    public async Task TriggerGlobalMarketAnalysisAsync_WithNoActiveScrapers_ShouldComplete()
    {
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperConfiguration>());

        await _sut.TriggerGlobalMarketAnalysisAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed global market analysis job");
        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TriggerGlobalMarketAnalysisAsync_WithActiveScrapers_ShouldTriggerAnalysis()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            TestFixtures.CreateTestScraperConfiguration(1, "Scraper 1"),
            TestFixtures.CreateTestScraperConfiguration(2, "Scraper 2")
        };
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        var completedRun = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        _mockRunRepo
            .Setup(x => x.GetByScraperConfigurationIdAsync(It.IsAny<int>(), 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { completedRun });

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TriggerSemanticAnalysisResponse { Success = true });

        await _sut.TriggerGlobalMarketAnalysisAsync();

        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.Is<TriggerSemanticAnalysisRequest>(r =>
                r.AnalysisTypes.Contains("market-analysis") &&
                r.Parameters.MarketConfig!.AnalysisScope == "global"), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task TriggerGlobalMarketAnalysisAsync_ShouldSkipScrapersWithNoCompletedRuns()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            TestFixtures.CreateTestScraperConfiguration(1, "Scraper 1")
        };
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        _mockRunRepo
            .Setup(x => x.GetByScraperConfigurationIdAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>()); // No runs

        await _sut.TriggerGlobalMarketAnalysisAsync();

        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task TriggerGlobalMarketAnalysisAsync_WhenManagerThrows_ShouldRethrow()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            TestFixtures.CreateTestScraperConfiguration(1, "Scraper 1")
        };
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        var completedRun = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        _mockRunRepo
            .Setup(x => x.GetByScraperConfigurationIdAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { completedRun });

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Analysis failed"));

        await Assert.ThrowsAsync<Exception>(() => _sut.TriggerGlobalMarketAnalysisAsync());
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Error in global market analysis job");
    }

    #endregion

    #region TriggerRecommendationRefreshAsync Tests

    [Fact]
    public async Task TriggerRecommendationRefreshAsync_WithNoActiveScrapers_ShouldComplete()
    {
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperConfiguration>());

        await _sut.TriggerRecommendationRefreshAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Completed recommendation refresh job");
    }

    [Fact]
    public async Task TriggerRecommendationRefreshAsync_WithActiveScraper_ShouldTriggerRecommendations()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            TestFixtures.CreateTestScraperConfiguration(1, "Scraper 1")
        };
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        var completedRun = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        _mockRunRepo
            .Setup(x => x.GetByScraperConfigurationIdAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { completedRun });

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TriggerSemanticAnalysisResponse { Success = true });

        await _sut.TriggerRecommendationRefreshAsync();

        _mockOrchestrator.Verify(
            x => x.TriggerSemanticAnalysisAsync(It.Is<TriggerSemanticAnalysisRequest>(r =>
                r.AnalysisTypes.Contains("recommendations") &&
                r.Parameters.RecommendationConfig!.MaxRecommendations == 100), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TriggerRecommendationRefreshAsync_WhenManagerThrows_ShouldRethrow()
    {
        var scrapers = new List<ScraperConfiguration>
        {
            TestFixtures.CreateTestScraperConfiguration(1, "Scraper 1")
        };
        _mockScraperRepo
            .Setup(x => x.GetActiveScrapersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(scrapers);

        var completedRun = TestFixtures.CreateTestScraperRun(1, 1, ScraperRunStatus.Completed);
        _mockRunRepo
            .Setup(x => x.GetByScraperConfigurationIdAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { completedRun });

        _mockOrchestrator
            .Setup(x => x.TriggerSemanticAnalysisAsync(It.IsAny<TriggerSemanticAnalysisRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Recommendations failed"));

        await Assert.ThrowsAsync<Exception>(() => _sut.TriggerRecommendationRefreshAsync());
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Error in recommendation refresh job");
    }

    #endregion
}
