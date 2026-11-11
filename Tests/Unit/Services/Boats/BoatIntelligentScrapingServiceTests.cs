using Moq;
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
/// Unit tests for <see cref="BoatIntelligentScrapingService"/> — the
/// narrow intelligent-scraping orchestration surface carved out of the
/// former BoatDataScrapingService god-class as part of T-0688.
///
/// Covers (all formerly on the god-interface):
/// - ScrapeIntelligentAsync
/// - ScrapeBoatModelAsync
/// - ScrapeBoatListingsAsync
/// - ScrapeBoatAsync
/// </summary>
public class BoatIntelligentScrapingServiceTests : TestBase
{
    private readonly Mock<IDatabaseConfigurationProvider> _mockConfigProvider;
    private readonly Mock<ISchemaGenerationService> _mockSchemaGenerationService;
    private readonly Mock<IPythonScraperBoatScrapingService> _mockPythonScraperService;
    private readonly Mock<IScraperConfigurationRepository> _mockScraperConfigRepository;
    private readonly Mock<IBoatUrlDiscoveryService> _mockUrlDiscoveryService;
    private readonly Mock<ILogger<BoatIntelligentScrapingService>> _mockLogger;
    private readonly BoatIntelligentScrapingService _sut;

    public BoatIntelligentScrapingServiceTests()
    {
        _mockConfigProvider = new Mock<IDatabaseConfigurationProvider>();
        _mockSchemaGenerationService = new Mock<ISchemaGenerationService>();
        _mockPythonScraperService = new Mock<IPythonScraperBoatScrapingService>();
        _mockScraperConfigRepository = new Mock<IScraperConfigurationRepository>();
        _mockUrlDiscoveryService = new Mock<IBoatUrlDiscoveryService>();
        _mockLogger = CreateMockLogger<BoatIntelligentScrapingService>();

        _mockConfigProvider.Setup(p => p.GetLlmConfigurationAsync()).ReturnsAsync(new LlmConfiguration());
        _mockSchemaGenerationService.Setup(s => s.GenerateBoatSpecsSchema()).Returns(new { type = "object" });
        _mockSchemaGenerationService.Setup(s => s.GenerateBoatListingSchema()).Returns(new { type = "object" });
        SetupDefaultScraperConfigurations(_mockScraperConfigRepository);

        _sut = new BoatIntelligentScrapingService(
            _mockConfigProvider.Object,
            _mockSchemaGenerationService.Object,
            _mockPythonScraperService.Object,
            _mockScraperConfigRepository.Object,
            _mockUrlDiscoveryService.Object,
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

    #region ScrapeIntelligentAsync Tests

    [Fact]
    public async Task ScrapeIntelligentAsync_WithValidUrl_ReturnsTrue()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeIntelligentAsync("https://sailboatdata.com/sailboat/catalina-34", 1);

        Assert.True(result);
    }

    [Fact]
    public async Task ScrapeIntelligentAsync_WithListingDataType_UsesListingSchema()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeIntelligentAsync("https://yachtworld.com/boats", 1, "boat_listing");

        Assert.True(result);
        _mockSchemaGenerationService.Verify(s => s.GenerateBoatListingSchema(), Times.Once);
    }

    [Fact]
    public async Task ScrapeIntelligentAsync_WithDefaultDataType_UsesSpecsSchema()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeIntelligentAsync("https://sailboatdata.com/sailboat/test", 1);

        Assert.True(result);
        _mockSchemaGenerationService.Verify(s => s.GenerateBoatSpecsSchema(), Times.Once);
    }

    [Fact]
    public async Task ScrapeIntelligentAsync_WhenPythonServiceFails_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ScrapeIntelligentAsync("https://sailboatdata.com/sailboat/test", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeIntelligentAsync_WhenExceptionOccurs_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service error"));

        var result = await _sut.ScrapeIntelligentAsync("https://sailboatdata.com/sailboat/test", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeIntelligentAsync_VerifiesRequestConfiguration()
    {
        var url = "https://sailboatdata.com/sailboat/test";
        var runId = 123;
        ScrapingRequestDto? capturedRequest = null;

        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .Callback<ScrapingRequestDto, CancellationToken>((r, _) => capturedRequest = r)
            .ReturnsAsync(true);

        await _sut.ScrapeIntelligentAsync(url, runId);

        Assert.NotNull(capturedRequest);
        Assert.Equal(url, capturedRequest.Url);
        Assert.Equal(runId, capturedRequest.RunId);
        Assert.True(capturedRequest.UseIntelligentDiscovery);
        Assert.NotNull(capturedRequest.Config);
    }

    #endregion

    #region ScrapeBoatModelAsync Tests

    [Fact]
    public async Task ScrapeBoatModelAsync_WithSourceUrl_ScrapesDirectly()
    {
        var sourceUrl = "https://sailboatdata.com/sailboat/beneteau-oceanis-41";
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatModelAsync("Beneteau", "Oceanis 41", 1, sourceUrl);

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(
            It.Is<ScrapingRequestDto>(r => r.Url == sourceUrl), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatModelAsync_WithoutSourceUrl_SearchesFirst()
    {
        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string>());

        var result = await _sut.ScrapeBoatModelAsync("Beneteau", "Oceanis 41", 1);

        Assert.False(result);
        _mockUrlDiscoveryService.Verify(d => d.FindSpecificationUrlsAsync("Beneteau", "Oceanis 41", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatModelAsync_WithValidUrlFound_ScrapesSuccessfully()
    {
        var discoveredUrl = "https://sailboatdata.com/sailboat/catalina-34";
        _mockUrlDiscoveryService.Setup(d => d.FindSpecificationUrlsAsync("Catalina", "34", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { discoveredUrl });
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatModelAsync("Catalina", "34", 1);

        Assert.True(result);
    }

    [Fact]
    public async Task ScrapeBoatModelAsync_WhenPythonServiceFails_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ScrapeBoatModelAsync("Beneteau", "Oceanis 41", 1, "https://sailboatdata.com/sailboat/beneteau-oceanis-41");

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatModelAsync_WhenExceptionOccurs_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        var result = await _sut.ScrapeBoatModelAsync("Beneteau", "Oceanis 41", 1, "https://sailboatdata.com/sailboat/beneteau-oceanis-41");

        Assert.False(result);
    }

    #endregion

    #region ScrapeBoatListingsAsync Tests

    [Fact]
    public async Task ScrapeBoatListingsAsync_WithValidUrl_ReturnsTrue()
    {
        var url = "https://yachtworld.com/boats-for-sale";
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatListingsAsync(url, 1);

        Assert.True(result);
        _mockPythonScraperService.Verify(p => p.ScrapeBoatListingsAsync(
            It.Is<ScrapingRequestDto>(r => r.Url == url && r.RunId == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatListingsAsync_WhenPythonServiceFails_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ScrapeBoatListingsAsync("https://yachtworld.com/boats-for-sale", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatListingsAsync_WhenExceptionOccurs_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        var result = await _sut.ScrapeBoatListingsAsync("https://yachtworld.com/boats-for-sale", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatListingsAsync_SetsCorrectDataType()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.ScrapeBoatListingsAsync("https://boattrader.com/boats-for-sale", 1);

        _mockPythonScraperService.Verify(p => p.ScrapeBoatListingsAsync(
            It.Is<ScrapingRequestDto>(r => r.DataType == "boat_listings"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScrapeBoatListingsAsync_WithCancellationDuringOperation_StopsGracefully()
    {
        var cts = new CancellationTokenSource();
        var tcs = new TaskCompletionSource<bool>();
        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .Returns(tcs.Task);

        var task = _sut.ScrapeBoatListingsAsync("https://yachtworld.com/boats", 1, cts.Token);
        cts.Cancel();
        tcs.SetCanceled();

        var result = await task;

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatListingsAsync_VerifiesRequestConfiguration()
    {
        var url = "https://yachtworld.com/boats-for-sale";
        var runId = 42;
        ScrapingRequestDto? capturedRequest = null;

        _mockPythonScraperService.Setup(p => p.ScrapeBoatListingsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .Callback<ScrapingRequestDto, CancellationToken>((r, _) => capturedRequest = r)
            .ReturnsAsync(true);

        await _sut.ScrapeBoatListingsAsync(url, runId);

        Assert.NotNull(capturedRequest);
        Assert.Equal(url, capturedRequest.Url);
        Assert.Equal(runId, capturedRequest.RunId);
        Assert.Equal("boat_listings", capturedRequest.DataType);
        Assert.NotNull(capturedRequest.Config);
        Assert.NotNull(capturedRequest.Config.ExtractionStrategy);
    }

    #endregion

    #region ScrapeBoatAsync Tests

    [Fact]
    public async Task ScrapeBoatAsync_WithValidUrl_ReturnsTrue()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ScrapeBoatAsync("TestMake", "TestModel", "https://sailboatdata.com/sailboat/test-boat", 1);

        Assert.True(result);
    }

    [Fact]
    public async Task ScrapeBoatAsync_WhenPythonServiceFails_ReturnsFalse()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ScrapeBoatAsync("TestMake", "TestModel", "https://sailboatdata.com/sailboat/test-boat", 1);

        Assert.False(result);
    }

    [Fact]
    public async Task ScrapeBoatAsync_DelegatestoScrapeBoatModelAsync()
    {
        _mockPythonScraperService.Setup(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.ScrapeBoatAsync("TestMake", "TestModel", "https://sailboatdata.com/sailboat/test-boat", 1);

        // ScrapeBoatAsync delegates to ScrapeBoatModelAsync, which calls
        // _pythonScraperService.ScrapeBoatSpecificationsAsync.
        _mockPythonScraperService.Verify(p => p.ScrapeBoatSpecificationsAsync(It.IsAny<ScrapingRequestDto>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Constructor Tests

    [Fact]
    public void Constructor_WithValidDependencies_CreatesService()
    {
        var sut = new BoatIntelligentScrapingService(
            _mockConfigProvider.Object,
            _mockSchemaGenerationService.Object,
            _mockPythonScraperService.Object,
            _mockScraperConfigRepository.Object,
            _mockUrlDiscoveryService.Object,
            _mockLogger.Object);

        Assert.NotNull(sut);
    }

    #endregion
}
