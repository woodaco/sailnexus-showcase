using Moq;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

public class WatchedBoatRescrapeJobTests
{
    private readonly Mock<IWatchedBoatRescrapeManager> _mockManager;
    private readonly Mock<ILogger<WatchedBoatRescrapeJob>> _mockLogger;
    private readonly Mock<IServiceDiscoveryService> _mockServiceDiscovery;

    public WatchedBoatRescrapeJobTests()
    {
        _mockManager = new Mock<IWatchedBoatRescrapeManager>();
        _mockLogger = new Mock<ILogger<WatchedBoatRescrapeJob>>();
        _mockServiceDiscovery = new Mock<IServiceDiscoveryService>();
        _mockServiceDiscovery
            .Setup(s => s.IsServiceReadyCached("python-scraper"))
            .Returns(true);
    }

    [Fact]
    public async Task ExecuteAsync_PythonReady_CallsManager()
    {
        var job = CreateJob();

        _mockManager
            .Setup(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WatchRescrapeResult
            {
                TotalWatchedListings = 10,
                DueForRescrape = 3,
                DispatchedCount = 3,
                ErrorCount = 0
            });

        await job.ExecuteAsync(CancellationToken.None);

        _mockManager.Verify(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_PythonNotReady_SkipsExecution()
    {
        _mockServiceDiscovery
            .Setup(s => s.IsServiceReadyCached("python-scraper"))
            .Returns(false);
        var job = CreateJob();

        await job.ExecuteAsync(CancellationToken.None);

        _mockManager.Verify(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_ManagerThrows_RethrowsForRetry()
    {
        var job = CreateJob();

        _mockManager
            .Setup(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB connection failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => job.ExecuteAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ExecuteAsync_Cancellation_HandledGracefully()
    {
        var job = CreateJob();

        _mockManager
            .Setup(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());

        await job.ExecuteAsync(CancellationToken.None);

        _mockManager.Verify(m => m.ProcessWatchedBoatsAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private WatchedBoatRescrapeJob CreateJob() => new(
        _mockManager.Object,
        _mockLogger.Object,
        _mockServiceDiscovery.Object);
}
