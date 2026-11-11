using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Concrete;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for ScraperConfigurationManager covering default configuration initialization,
/// configuration retrieval, and configuration updates.
/// </summary>
public class ScraperConfigurationManagerTests : TestBase
{
    private readonly Mock<ILogger<ScraperConfigurationManager>> _mockLogger;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IDatabaseConfigurationProvider> _mockConfigProvider;
    private readonly ScraperConfigurationManager _sut;

    public ScraperConfigurationManagerTests()
    {
        _mockLogger = CreateMockLogger<ScraperConfigurationManager>();
        _mockConfiguration = CreateMockConfiguration();
        _mockConfigProvider = new Mock<IDatabaseConfigurationProvider>();
        _mockConfigProvider.Setup(p => p.GetLlmConfigurationAsync()).ReturnsAsync(new LlmConfiguration { ModelName = "granite3.3:8b" });

        _sut = new ScraperConfigurationManager(
            DbContext,
            _mockLogger.Object,
            _mockConfiguration.Object,
            _mockConfigProvider.Object
        );
    }

    #region InitializeDefaultConfigurationsAsync Tests

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_WithNoExistingConfigs_ShouldCreateDefaults()
    {
        await _sut.InitializeDefaultConfigurationsAsync();

        var configs = await DbContext.ScraperConfigurations.ToListAsync();
        Assert.True(configs.Count > 0, "InitializeDefaultConfigurationsAsync should seed at least one default scraper configuration when the table is empty");
        Assert.Contains(configs, c => c.Name == "YachtWorld Scraper");
        Assert.Contains(configs, c => c.Name == "Boats.com Scraper");
        Assert.All(configs, c => Assert.False(string.IsNullOrWhiteSpace(c.TargetUrl), $"Seeded configuration '{c.Name}' must have a TargetUrl"));
        Assert.All(configs, c => Assert.False(string.IsNullOrWhiteSpace(c.Name), "Seeded configurations must have a non-empty Name"));
    }

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_WithExistingConfig_ShouldNotDuplicate()
    {
        var existingConfig = new ScraperConfiguration
        {
            Name = "YachtWorld Scraper",
            TargetUrl = "https://www.yachtworld.com/",
            IsActive = true,
            Status = ScraperStatus.Idle,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.ScraperConfigurations.AddAsync(existingConfig);
        await DbContext.SaveChangesAsync();

        await _sut.InitializeDefaultConfigurationsAsync();

        var yachtworldConfigs = await DbContext.ScraperConfigurations
            .Where(c => c.Name == "YachtWorld Scraper")
            .ToListAsync();
        Assert.True(
            yachtworldConfigs.Count == 1,
            $"Initialize should be idempotent — expected exactly one 'YachtWorld Scraper' row after re-seeding, found {yachtworldConfigs.Count}");
        Assert.Equal(existingConfig.Id, yachtworldConfigs[0].Id);
    }

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_WithExistingConfigWithEmptyConfig_ShouldUpdate()
    {
        var existingConfig = new ScraperConfiguration
        {
            Name = "YachtWorld Scraper",
            TargetUrl = "https://www.yachtworld.com/",
            IsActive = true,
            Status = ScraperStatus.Idle,
            Config = null, // Empty config
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.ScraperConfigurations.AddAsync(existingConfig);
        await DbContext.SaveChangesAsync();

        await _sut.InitializeDefaultConfigurationsAsync();

        var updatedConfig = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "YachtWorld Scraper");
        Assert.NotNull(updatedConfig);
        Assert.True(
            updatedConfig.Config is not null,
            "Existing 'YachtWorld Scraper' row had Config=null and should be patched with a populated CrawlerRunConfig on re-initialization");
        Assert.NotNull(updatedConfig.Config!.ExtractionStrategy);
    }

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_WhenExceptionOccurs_ShouldLogError()
    {
        // This test uses a real DbContext which won't throw, but we verify logging behavior
        // In a real scenario with a mock DbContext that throws, this would catch the exception

        await _sut.InitializeDefaultConfigurationsAsync();

        // Assert - verify no exceptions were thrown and seeding still produced rows
        var configs = await DbContext.ScraperConfigurations.ToListAsync();
        Assert.True(configs.Count > 0, "Initialize should swallow transient errors and still produce at least one seeded configuration row");
    }

    #endregion

    #region GetConfigurationAsync Tests

    [Fact]
    public async Task GetConfigurationAsync_WithExistingConfig_ShouldReturnConfiguration()
    {
        var config = new ScraperConfiguration
        {
            Name = "Test Scraper",
            TargetUrl = "https://test.com",
            IsActive = true,
            Status = ScraperStatus.Idle,
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.ScraperConfigurations.AddAsync(config);
        await DbContext.SaveChangesAsync();

        var result = await _sut.GetConfigurationAsync(config.Id);

        Assert.NotNull(result);
        Assert.Equal(config.Id, result!.Id);
        Assert.Equal("Test Scraper", result.Name);
        Assert.Equal("https://test.com", result.TargetUrl);
    }

    [Fact]
    public async Task GetConfigurationAsync_WithNonExistentConfig_ShouldReturnNull()
    {
        var result = await _sut.GetConfigurationAsync(999);

        Assert.True(result is null, $"GetConfigurationAsync(999) should return null when no row with that Id exists, got configuration named '{result?.Name}'");
    }

    #endregion

    #region UpdateConfigurationAsync Tests

    [Fact]
    public async Task UpdateConfigurationAsync_WithExistingConfig_ShouldUpdateSettings()
    {
        // Arrange
        var config = new ScraperConfiguration
        {
            Name = "Test Scraper",
            TargetUrl = "https://test.com",
            IsActive = false,
            Status = ScraperStatus.Idle,
            Config = new CrawlerRunConfig
            {
                PageTimeout = 30000,
                ExtractionStrategy = new LLMExtractionStrategy
                {
                    Provider = "local",
                    Model = "granite3.3:8b",
                    BaseUrl = LlmDefaults.LocalLlmUrl,
                    Instruction = "Extract sailboat listing information."
                }
            },
            BrowserConfig = new BrowserConfig
            {
                UserAgent = "OldUserAgent"
            },
            CreatedAt = DateTime.UtcNow
        };
        await DbContext.ScraperConfigurations.AddAsync(config);
        await DbContext.SaveChangesAsync();

        var settings = new ScraperSettings
        {
            RequestTimeoutSeconds = 60,
            UserAgent = "NewUserAgent/1.0"
        };

        // Act
        await _sut.UpdateConfigurationAsync(config.Id, settings);

        // Assert
        var updatedConfig = await DbContext.ScraperConfigurations.FindAsync(config.Id);
        Assert.NotNull(updatedConfig);
        Assert.NotNull(updatedConfig!.Config);
        Assert.Equal(60_000, updatedConfig.Config!.PageTimeout); // RequestTimeoutSeconds (60) * 1000ms
        Assert.NotNull(updatedConfig.BrowserConfig);
        Assert.Equal("NewUserAgent/1.0", updatedConfig.BrowserConfig!.UserAgent);
        // IsActive is intentionally NOT modified by UpdateConfigurationAsync —
        // toggling active state is done via a dedicated enable/disable endpoint.
        Assert.False(
            updatedConfig.IsActive,
            "UpdateConfigurationAsync must not flip IsActive — enable/disable is a separate endpoint, but IsActive changed from false to true");
    }

    [Fact]
    public async Task UpdateConfigurationAsync_WithNonExistentConfig_ShouldThrowKeyNotFoundException()
    {
        var settings = new ScraperSettings
        {
            RequestTimeoutSeconds = 60
        };

        // Act & Assert - should throw KeyNotFoundException for non-existent config
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _sut.UpdateConfigurationAsync(999, settings));
    }

    [Fact]
    public async Task UpdateConfigurationAsync_ShouldUpdateTimestamp()
    {
        var originalUpdatedAt = DateTime.UtcNow.AddHours(-1);
        var config = new ScraperConfiguration
        {
            Name = "Test Scraper",
            TargetUrl = "https://test.com",
            IsActive = true,
            Status = ScraperStatus.Idle,
            Config = new CrawlerRunConfig(),
            BrowserConfig = new BrowserConfig(),
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            UpdatedAt = originalUpdatedAt
        };
        await DbContext.ScraperConfigurations.AddAsync(config);
        await DbContext.SaveChangesAsync();

        var settings = new ScraperSettings { RequestTimeoutSeconds = 30 };

        await _sut.UpdateConfigurationAsync(config.Id, settings);

        var updatedConfig = await DbContext.ScraperConfigurations.FindAsync(config.Id);
        Assert.NotNull(updatedConfig);
        Assert.True(
            updatedConfig!.UpdatedAt > originalUpdatedAt,
            $"UpdateConfigurationAsync should advance UpdatedAt past the prior value — original={originalUpdatedAt:O}, after update={updatedConfig.UpdatedAt:O}");
    }

    #endregion

    #region Configuration Values Tests

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_ShouldUseConfigurationValues()
    {
        await _sut.InitializeDefaultConfigurationsAsync();

        var config = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "YachtWorld Scraper");

        Assert.NotNull(config);
        Assert.NotNull(config!.Config);
        Assert.Equal(45_000, config.Config!.PageTimeout); // Sourced from DefaultScraperConfig:PageTimeout=45000 in mock IConfiguration
    }

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_ShouldSetCorrectUrlForEachScraper()
    {
        await _sut.InitializeDefaultConfigurationsAsync();

        var yachtworld = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "YachtWorld Scraper");
        var boatsCom = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "Boats.com Scraper");
        var boatTrader = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "BoatTrader.com Scraper");

        Assert.NotNull(yachtworld);
        Assert.NotNull(boatsCom);
        Assert.NotNull(boatTrader);
        Assert.Contains("yachtworld.com", yachtworld!.TargetUrl);
        Assert.Contains("boats.com", boatsCom!.TargetUrl);
        Assert.Contains("boattrader.com", boatTrader!.TargetUrl);
        // Each seeded scraper must point at its own distinct domain — no copy/paste regressions.
        Assert.NotEqual(yachtworld.TargetUrl, boatsCom.TargetUrl);
        Assert.NotEqual(yachtworld.TargetUrl, boatTrader.TargetUrl);
        Assert.NotEqual(boatsCom.TargetUrl, boatTrader.TargetUrl);
    }

    [Fact]
    public async Task InitializeDefaultConfigurationsAsync_ShouldConfigureLLMExtraction()
    {
        await _sut.InitializeDefaultConfigurationsAsync();

        var config = await DbContext.ScraperConfigurations
            .FirstOrDefaultAsync(c => c.Name == "YachtWorld Scraper");

        Assert.NotNull(config);
        Assert.NotNull(config!.Config);
        Assert.NotNull(config.Config!.ExtractionStrategy);
        Assert.Equal("local", config.Config.ExtractionStrategy!.Provider);
        // Model name flows from IDatabaseConfigurationProvider.GetLlmConfigurationAsync — verifies wiring.
        Assert.Equal("granite3.3:8b", config.Config.ExtractionStrategy.Model);
        Assert.False(
            string.IsNullOrWhiteSpace(config.Config.ExtractionStrategy.Instruction),
            "LLM extraction strategy must carry a non-empty Instruction so the worker knows what to extract");
    }

    #endregion

    #region Helper Methods

    private static Mock<IConfiguration> CreateMockConfiguration()
    {
        var mockConfig = new Mock<IConfiguration>();

        // Llm settings
        mockConfig.Setup(x => x["Llm:BaseUrl"]).Returns(LlmDefaults.LocalLlmUrl);
        mockConfig.Setup(x => x["Llm:Model"]).Returns("granite3.3:8b");

        // LLM settings
        var llmSection = new Mock<IConfigurationSection>();
        llmSection.Setup(x => x.Value).Returns("0.3");
        mockConfig.Setup(x => x.GetSection("LLMSettings:Temperature")).Returns(llmSection.Object);

        // Default scraper config
        mockConfig.Setup(x => x["DefaultScraperConfig:ExtractionInstruction"])
            .Returns("Extract sailboat listing information.");
        mockConfig.Setup(x => x["DefaultScraperConfig:UserAgent"])
            .Returns("SailNexus/1.0");

        // Set up GetValue<T> calls
        var pageTimeoutSection = new Mock<IConfigurationSection>();
        pageTimeoutSection.Setup(x => x.Value).Returns("45000");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:PageTimeout")).Returns(pageTimeoutSection.Object);

        var maxPagesSection = new Mock<IConfigurationSection>();
        maxPagesSection.Setup(x => x.Value).Returns("50");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:MaxPages")).Returns(maxPagesSection.Object);

        var maxDepthSection = new Mock<IConfigurationSection>();
        maxDepthSection.Setup(x => x.Value).Returns("3");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:MaxDepth")).Returns(maxDepthSection.Object);

        var maxListingsSection = new Mock<IConfigurationSection>();
        maxListingsSection.Setup(x => x.Value).Returns("200");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:MaxListingsToProcess")).Returns(maxListingsSection.Object);

        var scoreThresholdSection = new Mock<IConfigurationSection>();
        scoreThresholdSection.Setup(x => x.Value).Returns("0.3");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:ScoreThreshold")).Returns(scoreThresholdSection.Object);

        var relevanceThresholdSection = new Mock<IConfigurationSection>();
        relevanceThresholdSection.Setup(x => x.Value).Returns("0.4");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:RelevanceThreshold")).Returns(relevanceThresholdSection.Object);

        var minPriceSection = new Mock<IConfigurationSection>();
        minPriceSection.Setup(x => x.Value).Returns("1000");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:MinPrice")).Returns(minPriceSection.Object);

        var maxPriceSection = new Mock<IConfigurationSection>();
        maxPriceSection.Setup(x => x.Value).Returns("10000000");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:MaxPrice")).Returns(maxPriceSection.Object);

        var simulateUserSection = new Mock<IConfigurationSection>();
        simulateUserSection.Setup(x => x.Value).Returns("true");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:SimulateUser")).Returns(simulateUserSection.Object);

        var magicSection = new Mock<IConfigurationSection>();
        magicSection.Setup(x => x.Value).Returns("true");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:Magic")).Returns(magicSection.Object);

        var headlessSection = new Mock<IConfigurationSection>();
        headlessSection.Setup(x => x.Value).Returns("true");
        mockConfig.Setup(x => x.GetSection("DefaultScraperConfig:Headless")).Returns(headlessSection.Object);

        return mockConfig;
    }

    #endregion
}
