using Moq;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="ScrapingProfileManager"/>. The manager is the
/// IDesign-style coordinator between the scraper repositories and the pure
/// <see cref="IScrapingProfileService"/> business logic — these tests cover
/// the orchestration paths (build, optimize, update, analyze, list) without
/// touching real EF infrastructure.
/// </summary>
public class ScrapingProfileManagerTests
{
    private readonly Mock<IScraperRunRepository> _mockRunRepository;
    private readonly Mock<IScraperConfigurationRepository> _mockConfigRepository;
    private readonly Mock<IScrapingProfileService> _mockProfileService;
    private readonly Mock<ILogger<ScrapingProfileManager>> _mockLogger;
    private readonly ScrapingProfileManager _sut;

    public ScrapingProfileManagerTests()
    {
        _mockRunRepository = new Mock<IScraperRunRepository>();
        _mockConfigRepository = new Mock<IScraperConfigurationRepository>();
        _mockProfileService = new Mock<IScrapingProfileService>();
        _mockLogger = new Mock<ILogger<ScrapingProfileManager>>();

        _sut = new ScrapingProfileManager(
            _mockRunRepository.Object,
            _mockConfigRepository.Object,
            _mockProfileService.Object,
            _mockLogger.Object);
    }

    [Fact]
    public void Constructor_NullRunRepository_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ScrapingProfileManager(
            null!, _mockConfigRepository.Object, _mockProfileService.Object, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_NullConfigRepository_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ScrapingProfileManager(
            _mockRunRepository.Object, null!, _mockProfileService.Object, _mockLogger.Object));
    }

    [Fact]
    public void Constructor_NullProfileService_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ScrapingProfileManager(
            _mockRunRepository.Object, _mockConfigRepository.Object, null!, _mockLogger.Object));
    }

    [Fact]
    public async Task BuildProfileAsync_ScraperFound_DelegatesToServiceWithHistoricalRuns()
    {
        var scraper = new ScraperConfiguration { Id = 42, Name = "test", BatchSize = 25 };
        var runs = new List<ScraperRun> { new() { Id = 1, ScraperConfigurationId = 42 } };
        var profile = new ScrapingProfile { ScraperConfigurationId = 42, BatchSize = 25 };

        _mockConfigRepository.Setup(r => r.GetByIdAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(scraper);
        _mockRunRepository.Setup(r => r.GetRecentByScraperAsync(42, 20, It.IsAny<CancellationToken>())).ReturnsAsync(runs);
        _mockProfileService.Setup(s => s.BuildProfile(scraper, runs)).Returns(profile);

        var result = await _sut.BuildProfileAsync(42);

        Assert.Same(profile, result);
        _mockProfileService.Verify(s => s.BuildProfile(scraper, runs), Times.Once);
    }

    [Fact]
    public async Task BuildProfileAsync_ScraperMissing_ReturnsDefaultProfileAndDoesNotCallService()
    {
        _mockConfigRepository.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((ScraperConfiguration?)null);

        var result = await _sut.BuildProfileAsync(99);

        Assert.Equal(99, result.ScraperConfigurationId);
        Assert.Equal(10, result.BatchSize);
        Assert.True(result.UseHeadlessBrowser);
        _mockProfileService.Verify(
            s => s.BuildProfile(It.IsAny<ScraperConfiguration>(), It.IsAny<List<ScraperRun>>()),
            Times.Never);
    }

    [Fact]
    public async Task GetOptimizedProfileAsync_BuildsThenOptimizesUsingAnalysis()
    {
        var scraper = new ScraperConfiguration { Id = 7, Name = "test" };
        var runs = new List<ScraperRun>();
        var baseProfile = new ScrapingProfile { ScraperConfigurationId = 7, BatchSize = 5 };
        var analysis = new ScrapingProfileAnalysis { ScraperId = 7, AverageSuccessRate = 0.95 };
        var optimized = new ScrapingProfile { ScraperConfigurationId = 7, BatchSize = 12 };

        _mockConfigRepository.Setup(r => r.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(scraper);
        _mockRunRepository.Setup(r => r.GetRecentByScraperAsync(7, It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(runs);
        _mockProfileService.Setup(s => s.BuildProfile(scraper, runs)).Returns(baseProfile);
        _mockProfileService.Setup(s => s.AnalyzeRunHistory(7, runs)).Returns(analysis);
        _mockProfileService.Setup(s => s.OptimizeProfile(baseProfile, analysis)).Returns(optimized);

        var result = await _sut.GetOptimizedProfileAsync(7);

        Assert.Same(optimized, result);
        _mockProfileService.Verify(s => s.OptimizeProfile(baseProfile, analysis), Times.Once);
    }

    [Fact]
    public async Task UpdateScraperFromProfileAsync_ScraperFound_AppliesProfileFieldsAndUpdates()
    {
        var scraper = new ScraperConfiguration
        {
            Id = 5,
            BatchSize = 10,
            PageDelay = 1000,
            TimeoutSeconds = 30,
        };
        _mockConfigRepository.Setup(r => r.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(scraper);

        var profile = new ScrapingProfile
        {
            BatchSize = 50,
            PageDelay = TimeSpan.FromMilliseconds(2000),
            RequestTimeout = TimeSpan.FromSeconds(60),
        };

        await _sut.UpdateScraperFromProfileAsync(5, profile);

        Assert.Equal(50, scraper.BatchSize);
        Assert.Equal(2000, scraper.PageDelay);
        Assert.Equal(60, scraper.TimeoutSeconds);
        _mockConfigRepository.Verify(r => r.UpdateAsync(scraper, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateScraperFromProfileAsync_ScraperMissing_DoesNotPersist()
    {
        _mockConfigRepository.Setup(r => r.GetByIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((ScraperConfiguration?)null);

        await _sut.UpdateScraperFromProfileAsync(99, new ScrapingProfile());

        _mockConfigRepository.Verify(r => r.UpdateAsync(It.IsAny<ScraperConfiguration>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AnalyzePerformanceAsync_DelegatesToServiceWithRecentRuns()
    {
        var runs = new List<ScraperRun> { new() { Id = 1 } };
        var analysis = new ScrapingProfileAnalysis { ScraperId = 3, TotalRunsAnalyzed = 1 };
        _mockRunRepository.Setup(r => r.GetRecentByScraperAsync(3, 50, It.IsAny<CancellationToken>())).ReturnsAsync(runs);
        _mockProfileService.Setup(s => s.AnalyzeRunHistory(3, runs)).Returns(analysis);

        var result = await _sut.AnalyzePerformanceAsync(3);

        Assert.Same(analysis, result);
    }

    [Fact]
    public async Task GetAllActiveProfilesAsync_OnlyIncludesActiveScrapers()
    {
        var active = new ScraperConfiguration { Id = 1, IsActive = true };
        var inactive = new ScraperConfiguration { Id = 2, IsActive = false };
        _mockConfigRepository.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperConfiguration> { active, inactive });
        _mockConfigRepository.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(active);
        _mockRunRepository.Setup(r => r.GetRecentByScraperAsync(1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());
        _mockProfileService.Setup(s => s.BuildProfile(active, It.IsAny<List<ScraperRun>>()))
            .Returns(new ScrapingProfile { ScraperConfigurationId = 1 });

        var result = await _sut.GetAllActiveProfilesAsync();

        Assert.Single(result);
        Assert.Equal(1, result[0].ScraperConfigurationId);
    }
}
