using Microsoft.AspNetCore.SignalR;
using Moq;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Models.Configuration;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Jobs;

/// <summary>
/// Unit tests for StaleRunCleanupJob
/// </summary>
public class StaleRunCleanupJobTests : TestBase
{
    private readonly Mock<IScraperRunRepository> _mockScraperRunRepository;
    private readonly Mock<IHubContext<ScraperHub>> _mockHubContext;
    private readonly Mock<IDatabaseConfigurationProvider> _mockConfigProvider;
    private readonly Mock<ILogger<StaleRunCleanupJob>> _mockLogger;
    private readonly StaleRunCleanupJob _sut;

    public StaleRunCleanupJobTests()
    {
        _mockScraperRunRepository = new Mock<IScraperRunRepository>();
        _mockHubContext = MockHelpers.CreateHubContext<ScraperHub>();
        _mockConfigProvider = new Mock<IDatabaseConfigurationProvider>();
        _mockLogger = CreateMockLogger<StaleRunCleanupJob>();

        // Default configuration - using database-driven config now
        _mockConfigProvider
            .Setup(c => c.GetJobExecutionConfigurationAsync())
            .ReturnsAsync(new JobExecutionConfiguration
            {
                StaleRunCleanupThresholdMinutes = 5,
                ForceCleanupThresholdHours = 1
            });

        _sut = new StaleRunCleanupJob(
            _mockScraperRunRepository.Object,
            _mockHubContext.Object,
            _mockConfigProvider.Object,
            _mockLogger.Object
        );
    }

    #region CleanupStaleRunsAsync Tests

    [Fact]
    public async Task CleanupStaleRunsAsync_WithNoStaleRuns_ShouldLogAndReturnEarly()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.CleanupStaleRunsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "No stale runs found");
        _mockScraperRunRepository.Verify(
            x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_WithStaleRuns_ShouldMarkThemAsFailed()
    {
        var staleRuns = new List<ScraperRun>
        {
            CreateStaleRun(1, DateTime.UtcNow.AddMinutes(-10)),
            CreateStaleRun(2, DateTime.UtcNow.AddMinutes(-15))
        };

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleRuns);

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleRuns);

        _mockScraperRunRepository
            .Setup(x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        await _sut.CleanupStaleRunsAsync();

        _mockScraperRunRepository.Verify(
            x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
            Times.Once);
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Cleaned up 2 stale runs");
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_ShouldUseConfiguredThreshold()
    {
        // Create a mock with custom threshold using database-driven config
        var mockConfigProvider = new Mock<IDatabaseConfigurationProvider>();
        mockConfigProvider
            .Setup(c => c.GetJobExecutionConfigurationAsync())
            .ReturnsAsync(new JobExecutionConfiguration
            {
                StaleRunCleanupThresholdMinutes = 10, // Custom threshold
                ForceCleanupThresholdHours = 1
            });

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalMinutes == 10), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        var job = new StaleRunCleanupJob(
            _mockScraperRunRepository.Object,
            _mockHubContext.Object,
            mockConfigProvider.Object,
            _mockLogger.Object
        );

        await job.CleanupStaleRunsAsync();

        _mockScraperRunRepository.Verify(
            x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalMinutes == 10), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_ShouldNotifyClientsViaSignalR()
    {
        // Arrange
        var activeRuns = new List<ScraperRun>
        {
            CreateStaleRun(1, DateTime.UtcNow.AddMinutes(-10))
        };

        var staleRuns = new List<ScraperRun>
        {
            CreateStaleRun(1, DateTime.UtcNow.AddMinutes(-10))
        };

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeRuns);

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleRuns);

        _mockScraperRunRepository
            .Setup(x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.CleanupStaleRunsAsync();

        // Assert
        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "StaleRunsCleanedUp",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "RefreshScraperStatus",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_WhenRepositoryThrows_ShouldRethrow()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await Assert.ThrowsAsync<Exception>(() => _sut.CleanupStaleRunsAsync());
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Error during stale run cleanup");
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_ShouldLogActiveRunsStatus()
    {
        var activeRuns = new List<ScraperRun>
        {
            CreateActiveRun(1, DateTime.UtcNow.AddMinutes(-2)),
            CreateActiveRun(2, DateTime.UtcNow.AddMinutes(-1))
        };

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeRuns);

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.CleanupStaleRunsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "2 active runs");
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_WithNoCleanedRuns_ShouldNotSendSignalR()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.CleanupStaleRunsAsync();

        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "StaleRunsCleanedUp",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    #endregion

    #region ForceCleanupAllStaleRunsAsync Tests

    [Fact]
    public async Task ForceCleanupAllStaleRunsAsync_WithNoStaleRuns_ShouldLogAndReturn()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalHours == 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.ForceCleanupAllStaleRunsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "No runs found older than 1 hours");
        _mockScraperRunRepository.Verify(
            x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ForceCleanupAllStaleRunsAsync_WithStaleRuns_ShouldCleanupWithOneHourThreshold()
    {
        var staleRuns = new List<ScraperRun>
        {
            CreateStaleRun(1, DateTime.UtcNow.AddHours(-2)),
            CreateStaleRun(2, DateTime.UtcNow.AddHours(-3))
        };

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalHours == 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleRuns);

        _mockScraperRunRepository
            .Setup(x => x.MarkStaleRunsAsFailedAsync(It.Is<TimeSpan>(t => t.TotalHours == 1), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        await _sut.ForceCleanupAllStaleRunsAsync();

        _mockScraperRunRepository.Verify(
            x => x.MarkStaleRunsAsFailedAsync(It.Is<TimeSpan>(t => t.TotalHours == 1), It.IsAny<CancellationToken>()),
            Times.Once);
        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Information, "Force cleanup completed: 2 runs");
    }

    [Fact]
    public async Task ForceCleanupAllStaleRunsAsync_ShouldNotifyClientsViaSignalR()
    {
        var staleRuns = new List<ScraperRun>
        {
            CreateStaleRun(1, DateTime.UtcNow.AddHours(-2))
        };

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleRuns);

        _mockScraperRunRepository
            .Setup(x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        await _sut.ForceCleanupAllStaleRunsAsync();

        _mockHubContext.Verify(
            x => x.Clients.All.SendCoreAsync(
                "StaleRunsCleanedUp",
                It.IsAny<object[]>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ForceCleanupAllStaleRunsAsync_WhenRepositoryThrows_ShouldRethrow()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        await Assert.ThrowsAsync<Exception>(() => _sut.ForceCleanupAllStaleRunsAsync());
        MockHelpers.VerifyLogErrorCalled(_mockLogger, "Error during force cleanup");
    }

    #endregion

    #region Edge Cases

    [Fact]
    public async Task CleanupStaleRunsAsync_WithManyActiveRuns_ShouldLogOnlyFirst10()
    {
        var activeRuns = Enumerable.Range(1, 15)
            .Select(i => CreateActiveRun(i, DateTime.UtcNow.AddMinutes(-i)))
            .ToList();

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeRuns);

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.CleanupStaleRunsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Debug, "5 more active runs");
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_WithRunWithoutHeartbeat_ShouldLogNever()
    {
        var runWithoutHeartbeat = new ScraperRun
        {
            Id = 1,
            ScraperConfigurationId = 1,
            Status = ScraperRunStatus.Running,
            StartTime = DateTime.UtcNow.AddMinutes(-10),
            LastHeartbeat = null // Never had a heartbeat
        };

        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { runWithoutHeartbeat });

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun> { runWithoutHeartbeat });

        _mockScraperRunRepository
            .Setup(x => x.MarkStaleRunsAsFailedAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        await _sut.CleanupStaleRunsAsync();

        MockHelpers.VerifyLogCalled(_mockLogger, LogLevel.Warning, "LastHeartbeat=never");
    }

    [Fact]
    public async Task CleanupStaleRunsAsync_DefaultThreshold_ShouldBeFiveMinutes()
    {
        _mockScraperRunRepository
            .Setup(x => x.GetRunningRunsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        _mockScraperRunRepository
            .Setup(x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalMinutes == 5), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ScraperRun>());

        await _sut.CleanupStaleRunsAsync();

        _mockScraperRunRepository.Verify(
            x => x.GetStaleRunsAsync(It.Is<TimeSpan>(t => t.TotalMinutes == 5), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #endregion

    #region Helper Methods

    private ScraperRun CreateStaleRun(int id, DateTime startTime)
    {
        return new ScraperRun
        {
            Id = id,
            ScraperConfigurationId = 1,
            Status = ScraperRunStatus.Running,
            StartTime = startTime,
            LastHeartbeat = startTime.AddMinutes(1) // Last heartbeat shortly after start
        };
    }

    private ScraperRun CreateActiveRun(int id, DateTime startTime)
    {
        return new ScraperRun
        {
            Id = id,
            ScraperConfigurationId = 1,
            Status = ScraperRunStatus.Running,
            StartTime = startTime,
            LastHeartbeat = DateTime.UtcNow.AddSeconds(-30) // Recent heartbeat
        };
    }

    #endregion
}
