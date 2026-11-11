using Moq;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Boats;
using SailNexus.Services.Configuration;
using SailNexus.Services.Extraction;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Boats;

/// <summary>
/// Unit tests for <see cref="BoatSpecificationsScrapingService"/> — the
/// narrow specifications-scraping surface carved out of the former
/// BoatDataScrapingService god-class as part of T-0688.
///
/// Covers:
/// - ScrapeBoatSpecificationsAsync (was a concrete-only public method)
/// - ScrapeFromUrlAsync × 2 overloads (was a concrete-only public method)
/// </summary>
public class BoatSpecificationsScrapingServiceTests : TestBase
{
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IDatabaseConfigurationProvider> _mockConfigProvider;
    private readonly Mock<IPythonScraperBoatScrapingService> _mockPythonScraperService;
    private readonly Mock<IScraperConfigurationRepository> _mockScraperConfigRepository;
    private readonly Mock<IBoatUrlDiscoveryService> _mockUrlDiscoveryService;
    private readonly Mock<ISchemaGenerationService> _mockSchemaGenerationService;
    private readonly Mock<ILogger<BoatSpecificationsScrapingService>> _mockLogger;
    private readonly BoatSpecificationsScrapingService _sut;

    public BoatSpecificationsScrapingServiceTests()
    {
        _mockConfiguration = new Mock<IConfiguration>();
        _mockConfigProvider = new Mock<IDatabaseConfigurationProvider>();
        _mockPythonScraperService = new Mock<IPythonScraperBoatScrapingService>();
        _mockScraperConfigRepository = new Mock<IScraperConfigurationRepository>();
        _mockUrlDiscoveryService = new Mock<IBoatUrlDiscoveryService>();
        _mockSchemaGenerationService = new Mock<ISchemaGenerationService>();
        _mockLogger = CreateMockLogger<BoatSpecificationsScrapingService>();

        _mockConfigProvider.Setup(p => p.GetLlmConfigurationAsync()).ReturnsAsync(new LlmConfiguration());
        SetupDefaultConfiguration(_mockConfiguration);
        SetupDefaultScraperConfigurations(_mockScraperConfigRepository);

        _mockSchemaGenerationService.Setup(s => s.GenerateBoatSpecsSchema()).Returns(new { type = "object" });
        _mockSchemaGenerationService.Setup(s => s.GenerateBoatListingSchema()).Returns(new { type = "object" });

        _sut = new BoatSpecificationsScrapingService(
            _mockConfiguration.Object,
            _mockConfigProvider.Object,
            _mockPythonScraperService.Object,
            _mockScraperConfigRepository.Object,
            _mockUrlDiscoveryService.Object,
            _mockSchemaGenerationService.Object,
            _mockLogger.Object);
    }

    private static void SetupDefaultScraperConfigurations(Mock<IScraperConfigurationRepository> mockRepo)
    {
        mockRepo.Setup(r => r.GetByTypeAsync("SailboatData", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperConfiguration { Id = 4, Name = "SailboatData", IsActive = true });
        mockRepo.Setup(r => r.GetByTypeAsync("YachtWorld", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperConfiguration { Id = 1, Name = "YachtWorld", IsActive = true });
        mockRepo.Setup(r => r.GetByTypeAsync("BoatListings", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperConfiguration { Id = 2, Name = "BoatListings", IsActive = true });
        mockRepo.Setup(r => r.GetByTypeAsync("BoatTrader", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScraperConfiguration { Id = 3, Name = "BoatTrader", IsActive = true });
        mockRepo.Setup(r => r.GetScrapersByDomainAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperConfiguration>());
    }

    private static void SetupDefaultConfiguration(Mock<IConfiguration> mockConfiguration)
    {
        mockConfiguration.Setup(c => c["Llm:BaseUrl"]).Returns(LlmDefaults.LocalLlmUrl);
        mockConfiguration.Setup(c => c["Llm:Model"]).Returns("llama2");
        mockConfiguration.Setup(c => c["PythonScraperService:BaseUrl"]).Returns("http://localhost:8000");
        mockConfiguration.Setup(c => c["ScrapingSettings:RequestTimeout"]).Returns("45000");
        mockConfiguration.Setup(c => c["ScrapingSettings:UserAgent"]).Returns("TestUserAgent");

        var mockSection = new Mock<IConfigurationSection>();
        mockSection.Setup(s => s.Value).Returns((string?)null);
        mockConfiguration.Setup(c => c.GetSection(It.IsAny<string>())).Returns(mockSection.Object);
    }

    #region ScrapeBoatSpecificationsAsync Tests

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WithValidMakeModelAndSourceUrl_ReturnsTrue()
    {
        var make = "Catalina";
        var model = "34";
        var runId = 1;
        var sourceUrl = "https://sailboatdata.com/sailboat/catalina-34";

        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatSpecificationsAsync(make, model, runId, sourceUrl);

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(
            It.Is<ScrapingRequestDto>(r => r.Url == sourceUrl && r.RunId == runId), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WithNoSourceUrl_SearchesForUrl()
    {
        var make = "Catalina";
        var model = "34";
        var runId = 1;
        var discoveredUrl = "https://sailboatdata.com/sailboat/catalina-34";

        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync(make, model, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { discoveredUrl });

        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatSpecificationsAsync(make, model, runId);

        Assert.True(result);
        _mockUrlDiscoveryService.Verify(d => d.FindSpecificationUrlsAsync(make, model, It.IsAny<CancellationToken>()), Times.Once);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(
            It.Is<ScrapingRequestDto>(r => r.Url == discoveredUrl), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WhenPythonServiceFails_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ScrapeBoatSpecificationsAsync("Catalina", "34", 1, "https://sailboatdata.com/sailboat/catalina-34");

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WhenExceptionOccurs_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        var result = await _sut.ScrapeBoatSpecificationsAsync("Catalina", "34", 1, "https://sailboatdata.com/sailboat/catalina-34");

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WithNoUrlFound_ReturnsFalse()
    {
        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>());

        var result = await _sut.ScrapeBoatSpecificationsAsync("NonExistent", "Unknown", 1);

        Assert.False(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task ScrapeBoatSpecificationsAsync_WithEmptyMake_HandlesGracefully(string? make)
    {
        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>());

        var result = await _sut.ScrapeBoatSpecificationsAsync(make ?? "", "34", 1);

        Assert.False(result);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task ScrapeBoatSpecificationsAsync_WithEmptyModel_HandlesGracefully(string? model)
    {
        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>());

        var result = await _sut.ScrapeBoatSpecificationsAsync("Catalina", model ?? "", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatSpecificationsAsync_WithCancellationDuringOperation_StopsGracefully()
    {
        var cts = new CancellationTokenSource();

        var tcs = new TaskCompletionSource<bool>();
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .Returns(tcs.Task);

        var task = _sut.ScrapeBoatSpecificationsAsync("Catalina", "34", 1, "https://sailboatdata.com/sailboat/catalina-34", cts.Token);
        cts.Cancel();
        tcs.SetCanceled();

        var result = await task;

        Assert.False(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task ScrapeBoatSpecificationsAsync_WithVariousRunIds_HandlesCorrectly(int runId)
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatSpecificationsAsync("Catalina", "34", runId, "https://sailboatdata.com/sailboat/catalina-34");

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(
            It.Is<ScrapingRequestDto>(r => r.RunId == runId), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region ScrapeFromUrlAsync Tests

    [Fact]
    public async Task ScrapeFromUrlAsync_WithValidUrl_ReturnsTrue()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeFromUrlAsync("https://sailboatdata.com/sailboat/catalina-34", 1);

        Assert.True(result);
    }

    [Fact]
    public async Task ScrapeFromUrlAsync_WithDataType_UsesCorrectMethod()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeFromUrlAsync("https://yachtworld.com/boats", 1, "boat_listing");

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeFromUrlAsync_WithDiscoveryDataType_UsesDiscoveryMethod()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatDiscoveryAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeFromUrlAsync("https://sailboatdata.com", 1, "boat_discovery");

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatDiscoveryAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeFromUrlAsync_WithSpecificationsDataType_UsesSpecificationsMethod()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeFromUrlAsync("https://sailboatdata.com/sailboat/beneteau-40", 1, "boat_specifications");

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeFromUrlAsync_WithUnknownDataType_DefaultsToSpecifications()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeFromUrlAsync("https://sailboatdata.com/sailboat/test", 1, "unknown_type");

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeFromUrlAsync_WithCancellationDuringOperation_StopsGracefully()
    {
        var cts = new CancellationTokenSource();

        var tcs = new TaskCompletionSource<bool>();
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .Returns(tcs.Task);

        var task = _sut.ScrapeFromUrlAsync("https://sailboatdata.com/sailboat/test", 1, cts.Token);
        cts.Cancel();
        tcs.SetCanceled();

        var result = await task;

        Assert.False(result);
    }

    #endregion

    #region Constructor Tests

    [Fact]
    public void Constructor_WithValidDependencies_CreatesService()
    {
        var sut = new BoatSpecificationsScrapingService(
            _mockConfiguration.Object,
            _mockConfigProvider.Object,
            _mockPythonScraperService.Object,
            _mockScraperConfigRepository.Object,
            _mockUrlDiscoveryService.Object,
            _mockSchemaGenerationService.Object,
            _mockLogger.Object);

        Assert.NotNull(sut);
    }

    #endregion
}
