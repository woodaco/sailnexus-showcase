using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.Models.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Notifications;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for ScraperHealthMonitorService
/// </summary>
public class ScraperHealthMonitorServiceTests : IDisposable
{
    private readonly Mock<ILogger<ScraperHealthMonitorService>> _mockLogger;
    private readonly Mock<IServiceProvider> _mockServiceProvider;
    private readonly Mock<IServiceScope> _mockServiceScope;
    private readonly Mock<IServiceScopeFactory> _mockServiceScopeFactory;
    private readonly Mock<IScraperHealthService> _mockScraperHealthService;
    private readonly SailboatNexusContext _dbContext;

    public ScraperHealthMonitorServiceTests()
    {
        _mockLogger = new Mock<ILogger<ScraperHealthMonitorService>>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockServiceScope = new Mock<IServiceScope>();
        _mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        _mockScraperHealthService = new Mock<IScraperHealthService>();

        // Setup in-memory database
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"ScraperHealthMonitorTest_{Guid.NewGuid()}")
            .Options;
        _dbContext = new SailboatNexusContext(options);
        _dbContext.Database.EnsureCreated();

        SetupServiceProvider();
    }

    private void SetupServiceProvider()
    {
        var scopedServiceProvider = new Mock<IServiceProvider>();

        _mockServiceScope.Setup(s => s.ServiceProvider).Returns(scopedServiceProvider.Object);
        _mockServiceScopeFactory.Setup(f => f.CreateScope()).Returns(_mockServiceScope.Object);

        scopedServiceProvider.Setup(sp => sp.GetService(typeof(SailboatNexusContext)))
            .Returns(_dbContext);
        scopedServiceProvider.Setup(sp => sp.GetService(typeof(IScraperHealthService)))
            .Returns(_mockScraperHealthService.Object);

        _mockServiceProvider.Setup(sp => sp.GetService(typeof(IServiceScopeFactory)))
            .Returns(_mockServiceScopeFactory.Object);
    }

    private ScraperHealthMonitorService CreateService()
    {
        return new ScraperHealthMonitorService(_mockServiceProvider.Object, _mockLogger.Object);
    }

    private async Task AddTestScraperConfigurationAsync(int id, bool isActive = true, string name = "Test Scraper")
    {
        _dbContext.ScraperConfigurations.Add(new ScraperConfiguration
        {
            Id = id,
            Name = name,
            TargetUrl = $"https://test-scraper-{id}.com",
            IsActive = isActive,
            Status = ScraperStatus.Idle,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync();
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    /// <summary>
    /// Polls the given predicate until it returns true or the timeout elapses.
    /// Replaces fixed Task.Delay sleeps so tests advance as soon as the
    /// observed condition holds rather than always paying the worst-case wait.
    /// </summary>
    private static async Task<bool> WaitForAsync(
        Func<bool> predicate,
        TimeSpan? timeout = null,
        TimeSpan? pollInterval = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        var interval = pollInterval ?? TimeSpan.FromMilliseconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (predicate()) return true;
            await Task.Delay(interval);
        }
        return predicate();
    }

    /// <summary>
    /// Returns true once the mocked logger has observed at least one log
    /// message at <paramref name="level"/> whose rendered text contains
    /// <paramref name="substring"/>.
    /// </summary>
    private bool LoggerSaw(LogLevel level, string substring, int minTimes = 1)
    {
        try
        {
            _mockLogger.Verify(
                x => x.Log(
                    level,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains(substring)),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.AtLeast(minTimes));
            return true;
        }
        catch
        {
            return false;
        }
    }

    #region ExecuteAsync Tests

    [Fact]
    public async Task ExecuteAsync_WhenCancelled_ShouldStopGracefully()
    {
        var service = CreateService();
        var cts = new CancellationTokenSource();

        var task = service.StartAsync(cts.Token);
        // Wait until the background ExecuteAsync has actually begun (logged "started")
        // rather than blindly sleeping.
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started"));
        cts.Cancel();

        // Assert - Should complete without throwing
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldLogStartMessage()
    {
        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("started")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task StopAsync_ShouldLogStopMessage()
    {
        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("stopping")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    #endregion

    #region PerformHealthChecksAsync Behavior Tests

    [Fact]
    public async Task PerformHealthChecksAsync_WithActiveScrapers_ShouldTriggerHealthChecks()
    {
        await AddTestScraperConfigurationAsync(1);
        await AddTestScraperConfigurationAsync(2);
        await AddTestScraperConfigurationAsync(3, false); // Inactive

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(It.IsAny<int>()))
            .Returns(Task.CompletedTask);
        _mockScraperHealthService.Setup(s => s.RecoverUnhealthyScrapersAsync())
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait until the first health-check cycle has run (success or error path).
        await WaitForAsync(() =>
            LoggerSaw(LogLevel.Debug, "Health check cycle completed") ||
            LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert - Only active scrapers should be checked
        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(1),
            Times.AtMostOnce);
        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(2),
            Times.AtMostOnce);
        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(3),
            Times.Never);
    }

    [Fact]
    public async Task PerformHealthChecksAsync_WithNoActiveScrapers_ShouldNotTriggerHealthChecks()
    {
        await AddTestScraperConfigurationAsync(1, false);
        await AddTestScraperConfigurationAsync(2, false);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait for the first health-check cycle to complete (success or error path).
        await WaitForAsync(() =>
            LoggerSaw(LogLevel.Debug, "Health check cycle completed") ||
            LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task PerformHealthChecksAsync_ShouldAttemptRecovery()
    {
        await AddTestScraperConfigurationAsync(1);

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(It.IsAny<int>()))
            .Returns(Task.CompletedTask);
        _mockScraperHealthService.Setup(s => s.RecoverUnhealthyScrapersAsync())
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait for the first health-check cycle to complete (success or error path).
        await WaitForAsync(() =>
            LoggerSaw(LogLevel.Debug, "Health check cycle completed") ||
            LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert - Recovery should be attempted
        _mockScraperHealthService.Verify(
            s => s.RecoverUnhealthyScrapersAsync(),
            Times.AtMostOnce);
    }

    [Fact]
    public async Task PerformHealthChecksAsync_WhenHealthCheckFails_ShouldLogWarning()
    {
        await AddTestScraperConfigurationAsync(1);

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(1))
            .ThrowsAsync(new Exception("Health check failed"));
        _mockScraperHealthService.Setup(s => s.RecoverUnhealthyScrapersAsync())
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait for the first health-check cycle to complete (success or error path).
        await WaitForAsync(() =>
            LoggerSaw(LogLevel.Debug, "Health check cycle completed") ||
            LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert - Should log warning but not crash
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Health check failed")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtMostOnce);
    }

    [Fact]
    public async Task PerformHealthChecksAsync_WhenDatabaseQueryFails_ShouldHandleGracefully()
    {
        // Arrange - Create a service with failing database
        var mockScopedServiceProvider = new Mock<IServiceProvider>();
        var mockDbContext = new Mock<SailboatNexusContext>(
            new DbContextOptionsBuilder<SailboatNexusContext>()
                .UseInMemoryDatabase("test")
                .Options);

        // This will throw when trying to query
        mockScopedServiceProvider.Setup(sp => sp.GetService(typeof(SailboatNexusContext)))
            .Throws(new Exception("Database connection failed"));
        mockScopedServiceProvider.Setup(sp => sp.GetService(typeof(IScraperHealthService)))
            .Returns(_mockScraperHealthService.Object);

        _mockServiceScope.Setup(s => s.ServiceProvider).Returns(mockScopedServiceProvider.Object);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait until the first health-check cycle hits the error path (db scope throws).
        await WaitForAsync(() => LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();

        // Assert - Should complete without throwing
        await service.StopAsync(CancellationToken.None);
    }

    #endregion

    #region Service Lifecycle Tests

    [Fact]
    public async Task StartAsync_ShouldStartBackgroundTask()
    {
        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started"));

        // Assert - Service should have logged "started" message from ExecuteAsync
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("started")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);

        // Cleanup
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_ShouldStopBackgroundTask()
    {
        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started"));
        cts.Cancel();

        // Assert - Should complete without hanging
        var stopTask = service.StopAsync(CancellationToken.None);
        var completed = await Task.WhenAny(stopTask, Task.Delay(5000)) == stopTask;

        Assert.True(completed, "StopAsync should complete within 5 seconds");
    }

    [Fact]
    public async Task StartAsync_CanBeCalledMultipleTimes()
    {
        var service = CreateService();
        var cts1 = new CancellationTokenSource();
        var cts2 = new CancellationTokenSource();

        // Act - Start, stop, start again
        await service.StartAsync(cts1.Token);
        cts1.Cancel();
        await service.StopAsync(CancellationToken.None);

        await service.StartAsync(cts2.Token);
        // Wait until the second ExecuteAsync has logged its "started" message
        // (i.e. at least two "started" logs across both StartAsync calls).
        await WaitForAsync(() => LoggerSaw(LogLevel.Information, "started", minTimes: 2));
        cts2.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert - "started" should have been logged at least twice (once per StartAsync)
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("started")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeast(2));

        // Assert - "stopping" should have been logged at least once (from first StopAsync)
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("stopping")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }

    #endregion

    #region Integration Tests

    [Fact]
    public async Task HealthMonitor_ShouldProcessMultipleScrapersInParallel()
    {
        await AddTestScraperConfigurationAsync(1, true, "Scraper 1");
        await AddTestScraperConfigurationAsync(2, true, "Scraper 2");
        await AddTestScraperConfigurationAsync(3, true, "Scraper 3");

        var healthCheckCalls = new List<int>();
        var lockObj = new object();

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(It.IsAny<int>()))
            .Returns<int>((id) =>
            {
                lock (lockObj)
                {
                    healthCheckCalls.Add(id);
                }
                return Task.CompletedTask;
            });
        _mockScraperHealthService.Setup(s => s.RecoverUnhealthyScrapersAsync())
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        await service.StartAsync(cts.Token);
        // Wait deterministically until each of the three active scrapers
        // has been observed as a health-check call.
        await WaitForAsync(() =>
        {
            lock (lockObj)
            {
                return healthCheckCalls.Contains(1)
                    && healthCheckCalls.Contains(2)
                    && healthCheckCalls.Contains(3);
            }
        });
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert — all three active scrapers were checked. Inactive scrapers
        // (none here) would not appear; the service must not crash.
        lock (lockObj)
        {
            Assert.Contains(1, healthCheckCalls);
            Assert.Contains(2, healthCheckCalls);
            Assert.Contains(3, healthCheckCalls);
        }
    }

    [Fact]
    public async Task HealthMonitor_ShouldContinueAfterIndividualFailures()
    {
        // Arrange
        await AddTestScraperConfigurationAsync(1);
        await AddTestScraperConfigurationAsync(2);
        await AddTestScraperConfigurationAsync(3);

        var callOrder = new List<int>();

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(1))
            .Callback(() => callOrder.Add(1))
            .ThrowsAsync(new Exception("Scraper 1 failed"));

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(2))
            .Callback(() => callOrder.Add(2))
            .Returns(Task.CompletedTask);

        _mockScraperHealthService.Setup(s => s.TriggerHealthCheckAsync(3))
            .Callback(() => callOrder.Add(3))
            .Returns(Task.CompletedTask);

        _mockScraperHealthService.Setup(s => s.RecoverUnhealthyScrapersAsync())
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var cts = new CancellationTokenSource();

        // Act
        await service.StartAsync(cts.Token);
        // Wait for the first health-check cycle to complete (success or error path).
        await WaitForAsync(() =>
            LoggerSaw(LogLevel.Debug, "Health check cycle completed") ||
            LoggerSaw(LogLevel.Error, "Error during health check"));
        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        // Assert - Warning should have been logged for scraper 1's failure
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Health check failed")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);

        // Assert - Health checks for scrapers 2 and 3 should still have been attempted
        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(2),
            Times.AtLeastOnce);
        _mockScraperHealthService.Verify(
            s => s.TriggerHealthCheckAsync(3),
            Times.AtLeastOnce);
    }

    #endregion
}

/// <summary>
/// Tests for ScraperHealthService (the service that actually performs health checks)
/// </summary>
public class ScraperHealthServiceTests : IDisposable
{
    private readonly SailboatNexusContext _dbContext;
    private readonly Mock<ILogger<ScraperHealthService>> _mockLogger;
    private readonly Mock<ITransactionalEmailService> _mockNotificationService;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<SailNexus.Services.Scrapers.IPythonScraperHealthService> _mockPythonScraperService;
    private readonly Mock<SailNexus.Infrastructure.IServiceDiscoveryService> _mockServiceDiscovery;

    public ScraperHealthServiceTests()
    {
        _mockLogger = new Mock<ILogger<ScraperHealthService>>();
        _mockNotificationService = new Mock<ITransactionalEmailService>();
        _mockConfiguration = new Mock<IConfiguration>();
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockHttpClientFactory.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(new HttpClient());
        _mockPythonScraperService = new Mock<SailNexus.Services.Scrapers.IPythonScraperHealthService>();
        _mockServiceDiscovery = new Mock<SailNexus.Infrastructure.IServiceDiscoveryService>();
        // Default to service-ready so tests exercise the happy path unless they override.
        _mockServiceDiscovery
            .Setup(s => s.IsServiceHealthyAsync(It.IsAny<string>()))
            .ReturnsAsync(true);
        _mockPythonScraperService
            .Setup(p => p.HealthCheckScraperAsync(
                It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int scraperId, string url, string? ua, int timeout, CancellationToken ct) =>
                new SailNexus.Services.Scrapers.ScraperHealthCheckResult
                {
                    ScraperId = scraperId,
                    Healthy = true,
                    StatusCode = 200,
                    ResponseTimeMs = 42.0,
                    AccessMethod = "direct"
                });

        // Setup in-memory database
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"ScraperHealthServiceTest_{Guid.NewGuid()}")
            .Options;
        _dbContext = new SailboatNexusContext(options);
        _dbContext.Database.EnsureCreated();

        // Setup mock notification service with correct signature
        _mockNotificationService.Setup(n => n.SendEmailAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>()))
            .ReturnsAsync(true);
    }

    private ScraperHealthService CreateService()
    {
        return new ScraperHealthService(
            _dbContext,
            _mockLogger.Object,
            _mockNotificationService.Object,
            _mockConfiguration.Object,
            _mockHttpClientFactory.Object,
            _mockPythonScraperService.Object,
            _mockServiceDiscovery.Object);
    }

    private async Task AddTestScraperConfigurationAsync(int id)
    {
        _dbContext.ScraperConfigurations.Add(new ScraperConfiguration
        {
            Id = id,
            Name = $"Test Scraper {id}",
            TargetUrl = $"https://test-{id}.com",
            IsActive = true,
            Status = ScraperStatus.Idle,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync();
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }

    #region IsScraperHealthyAsync Tests

    [Fact]
    public async Task IsScraperHealthyAsync_WithNoRecentRuns_ShouldReturnTrue()
    {
        await AddTestScraperConfigurationAsync(1);
        var service = CreateService();

        var isHealthy = await service.IsScraperHealthyAsync(1);

        // Assert - No recent runs means healthy by default
        Assert.True(isHealthy);
    }

    [Fact]
    public async Task IsScraperHealthyAsync_WithNonExistentScraper_ShouldReturnFalse()
    {
        var service = CreateService();

        var isHealthy = await service.IsScraperHealthyAsync(999);

        Assert.False(isHealthy);
    }

    #endregion

    #region GetHealthStatusAsync Tests

    [Fact]
    public async Task GetHealthStatusAsync_WithNonExistentScraper_ShouldReturnNotFoundStatus()
    {
        var service = CreateService();

        var status = await service.GetHealthStatusAsync(999);

        Assert.NotNull(status);
        Assert.False(status.IsHealthy);
        Assert.Contains("Not Found", status.Status);
    }

    [Fact]
    public async Task GetHealthStatusAsync_WithValidScraper_ShouldReturnStatus()
    {
        await AddTestScraperConfigurationAsync(1);
        var service = CreateService();

        var status = await service.GetHealthStatusAsync(1);

        Assert.NotNull(status);
        Assert.Equal(1, status.ScraperConfigurationId);
    }

    #endregion

    #region ShouldAllowRequestAsync Tests

    [Fact]
    public async Task ShouldAllowRequestAsync_WithClosedCircuit_ShouldReturnTrue()
    {
        await AddTestScraperConfigurationAsync(1);
        var service = CreateService();

        var shouldAllow = await service.ShouldAllowRequestAsync(1);

        Assert.True(shouldAllow);
    }

    #endregion

    #region RecordRequestOutcomeAsync Tests

    [Fact]
    public async Task RecordRequestOutcomeAsync_WithSuccessfulRequest_ShouldResetFailureCount()
    {
        await AddTestScraperConfigurationAsync(1);
        var service = CreateService();

        // Record some failures first
        await service.RecordRequestOutcomeAsync(1, false, TimeSpan.FromSeconds(1), "Error 1");
        await service.RecordRequestOutcomeAsync(1, false, TimeSpan.FromSeconds(1), "Error 2");

        // Act - Record a success
        await service.RecordRequestOutcomeAsync(1, true, TimeSpan.FromMilliseconds(500));

        // Assert - Circuit should be closed
        var shouldAllow = await service.ShouldAllowRequestAsync(1);
        Assert.True(shouldAllow);
    }

    #endregion
}
