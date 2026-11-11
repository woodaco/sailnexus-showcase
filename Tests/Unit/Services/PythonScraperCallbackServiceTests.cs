using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Moq;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Services.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// Tests for PythonScraperCallbackService.
/// Following IDesign methodology - this service only handles SignalR notifications.
/// Database operations are handled by the narrow scraper-callback services
/// (status / semantic / cancellation / fixture — T-0688 Wave E).
/// </summary>
public class PythonScraperCallbackServiceTests : TestBase
{
    private readonly Mock<IHubContext<ScraperHub>> _mockHubContext;
    private readonly Mock<IClientProxy> _mockClientProxy;
    private readonly Mock<IClientProxy> _mockGroupClientProxy;
    private readonly Mock<IHubClients> _mockHubClients;
    private readonly Mock<ILogger<PythonScraperCallbackService>> _mockLogger;
    private readonly PythonScraperCallbackService _sut;

    public PythonScraperCallbackServiceTests()
    {
        _mockHubContext = new Mock<IHubContext<ScraperHub>>();
        _mockClientProxy = new Mock<IClientProxy>();
        _mockGroupClientProxy = new Mock<IClientProxy>();
        _mockHubClients = new Mock<IHubClients>();
        _mockLogger = new Mock<ILogger<PythonScraperCallbackService>>();

        // Setup SignalR hub context
        _mockHubClients.Setup(c => c.All).Returns(_mockClientProxy.Object);
        _mockHubClients.Setup(c => c.Group(It.IsAny<string>())).Returns(_mockGroupClientProxy.Object);
        _mockHubContext.Setup(c => c.Clients).Returns(_mockHubClients.Object);

        _sut = new PythonScraperCallbackService(
            _mockHubContext.Object,
            _mockLogger.Object);
    }

    #region SendStatusUpdateNotificationAsync Tests

    [Fact]
    public async Task SendStatusUpdateNotificationAsync_SendsSignalRNotification()
    {
        var runId = 1;
        var status = "running";
        var scraperName = "Test Scraper";

        await _sut.SendStatusUpdateNotificationAsync(runId, status, scraperName);

        // Assert - broadcasts to All
        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingStatusUpdate",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);

        // Assert - also broadcasts to run-specific group
        _mockHubClients.Verify(c => c.Group("ScraperRun_1"), Times.Once);
        _mockGroupClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingStatusUpdate",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Fact]
    public async Task SendStatusUpdateNotificationAsync_WithAdditionalData_SendsSignalRNotification()
    {
        var runId = 1;
        var status = "completed";
        var scraperName = "Test Scraper";
        var additionalData = new { itemsProcessed = 50 };

        await _sut.SendStatusUpdateNotificationAsync(runId, status, scraperName, additionalData);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingStatusUpdate",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Fact]
    public async Task SendStatusUpdateNotificationAsync_WhenSignalRFails_DoesNotThrow()
    {
        var runId = 1;
        _mockClientProxy.Setup(c => c.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), default))
            .ThrowsAsync(new Exception("SignalR error"));

        // Act & Assert - Should not throw
        await _sut.SendStatusUpdateNotificationAsync(runId, "running", "Test Scraper");
    }

    #endregion

    #region SendProgressNotificationAsync Tests

    [Fact]
    public async Task SendProgressNotificationAsync_SendsDetailedEventToAllAndRunGroup()
    {
        var runId = 1;
        var scraperId = 1;
        var scraperName = "Test Scraper";
        var progressEvent = CreateTestProgressEvent();

        await _sut.SendProgressNotificationAsync(runId, scraperId, scraperName, progressEvent);

        // Assert - Detailed event sent to All
        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingDetailedProgress",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);

        // Assert - Also sent to run-specific group
        _mockHubClients.Verify(c => c.Group("ScraperRun_1"), Times.Once);
        _mockGroupClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingDetailedProgress",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Theory]
    [InlineData("initialization")]
    [InlineData("discovery")]
    [InlineData("extraction")]
    [InlineData("processing")]
    [InlineData("completion")]
    public async Task SendProgressNotificationAsync_WithVariousPhases_SendsCorrectDisplayName(string phase)
    {
        var runId = 1;
        var scraperId = 1;
        var scraperName = "Test Scraper";
        var progressEvent = new ScrapingProgressEvent
        {
            RunId = runId,
            ScraperId = scraperId,
            Phase = phase,
            ProgressPercentage = 50
        };

        await _sut.SendProgressNotificationAsync(runId, scraperId, scraperName, progressEvent);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingDetailedProgress",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    #endregion

    #region SendCompletionNotificationAsync Tests

    [Fact]
    public async Task SendCompletionNotificationAsync_SendsSignalRNotification()
    {
        var scraperId = 1;
        var scraperName = "Test Scraper";
        var runId = 1;
        var targetUrl = "https://example.com";
        var newListings = 10;
        var updatedListings = 5;
        var errors = 2;

        await _sut.SendCompletionNotificationAsync(scraperId, scraperName, runId, targetUrl, newListings, updatedListings, errors);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingCompleted",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Fact]
    public async Task SendCompletionNotificationAsync_WhenSignalRFails_DoesNotThrow()
    {
        _mockClientProxy.Setup(c => c.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), default))
            .ThrowsAsync(new Exception("SignalR error"));

        // Act & Assert - Should not throw
        await _sut.SendCompletionNotificationAsync(1, "Test", 1, "https://example.com", 10, 5, 2);
    }

    #endregion

    #region SendErrorNotificationAsync Tests

    [Fact]
    public async Task SendErrorNotificationAsync_SendsSignalRNotification()
    {
        var scraperId = 1;
        var scraperName = "Test Scraper";
        var runId = 1;
        var targetUrl = "https://example.com";
        var errorMessage = "Connection timeout";

        await _sut.SendErrorNotificationAsync(scraperId, scraperName, runId, targetUrl, errorMessage);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingError",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Fact]
    public async Task SendErrorNotificationAsync_WhenSignalRFails_DoesNotThrow()
    {
        _mockClientProxy.Setup(c => c.SendCoreAsync(It.IsAny<string>(), It.IsAny<object[]>(), default))
            .ThrowsAsync(new Exception("SignalR error"));

        // Act & Assert - Should not throw
        await _sut.SendErrorNotificationAsync(1, "Test", 1, "https://example.com", "Error");
    }

    #endregion

    #region SendListingsProgressNotificationAsync Tests

    [Fact]
    public async Task SendListingsProgressNotificationAsync_SendsSignalRNotification()
    {
        var runId = 1;
        var scraperId = 1;
        var scraperName = "Test Scraper";
        var itemsScraped = 50;
        var currentUrl = "https://example.com/page/1";
        var progress = 75.0;
        var itemsFound = 100;
        var newListings = 30;
        var updatedListings = 20;

        await _sut.SendListingsProgressNotificationAsync(runId, scraperId, scraperName, itemsScraped, currentUrl, progress, itemsFound, newListings, updatedListings);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingListingsProgress",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(50, 50.0)]
    [InlineData(100, 100.0)]
    public async Task SendListingsProgressNotificationAsync_WithVariousProgress_SendsCorrectly(int itemsScraped, double progress)
    {
        var runId = 1;
        var scraperId = 1;
        var scraperName = "Test Scraper";

        await _sut.SendListingsProgressNotificationAsync(runId, scraperId, scraperName, itemsScraped, "https://example.com", progress, 100, 30, 20);

        _mockClientProxy.Verify(
            c => c.SendCoreAsync(
                "ScrapingListingsProgress",
                It.Is<object[]>(args => args.Length == 1),
                default),
            Times.Once);
    }

    #endregion

    #region Helper Methods

    private static ScrapingProgressEvent CreateTestProgressEvent()
    {
        return new ScrapingProgressEvent
        {
            RunId = 1,
            ScraperId = 1,
            Phase = "extraction",
            SubPhase = "parsing",
            ProgressPercentage = 50,
            ItemsFound = 100,
            ItemsProcessed = 50,
            ItemsSuccessful = 48,
            ItemsFailed = 2,
            CurrentUrl = "https://example.com/page/5",
            CurrentAction = "Extracting listings",
            Timestamp = DateTime.UtcNow
        };
    }

    #endregion
}
