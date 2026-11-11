using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using SailNexus.Controllers.Health;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Configuration;
using Xunit;
using IHealthCheckService = SailNexus.Monitoring.IHealthCheckService;
using MonitoringServiceHealthStatus = SailNexus.Monitoring.MonitoringServiceHealthStatus;
using SystemHealthStatus = SailNexus.DTOs.Analytics.SystemHealthStatus;
using CommonHealthComponentDto = SailNexus.DTOs.Common.HealthComponentDto;
using SystemHealthDto = SailNexus.DTOs.Common.SystemHealthDto;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Admin-only system-level diagnostics formerly on the partial
/// HealthController: GetScraperHealth, GetDetailedHealth, GetServiceHealth,
/// GetServiceHealthHistory, GetSystemHealth, GetDatabaseHealth,
/// GetDatabaseDiagnostics, SeedDatabase. Split into its own test class
/// under T-0687 to mirror the new HealthDiagnosticsController.
/// </summary>
public class HealthDiagnosticsControllerTests : TestBase
{
    private readonly Mock<IHealthManager> _mockHealthManager;
    private readonly Mock<IHealthCheckService> _mockHealthCheckService;
    private readonly Mock<IDatabaseSeedService> _mockDatabaseSeedService;
    private readonly Mock<ILogger<HealthDiagnosticsController>> _mockLogger;
    private readonly HealthDiagnosticsController _sut;

    public HealthDiagnosticsControllerTests()
    {
        _mockHealthManager = new Mock<IHealthManager>();
        _mockHealthCheckService = new Mock<IHealthCheckService>();
        _mockDatabaseSeedService = new Mock<IDatabaseSeedService>();
        _mockLogger = CreateMockLogger<HealthDiagnosticsController>();

        _sut = new HealthDiagnosticsController(
            _mockHealthManager.Object,
            _mockHealthCheckService.Object,
            _mockDatabaseSeedService.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetScraperHealth Tests

    [Fact]
    public async Task GetScraperHealth_ShouldReturnHealthStatus()
    {
        var scraperHealth = new CommonHealthComponentDto
        {
            Name = "Scrapers",
            Status = "Active"
        };
        _mockHealthManager.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(scraperHealth);

        var result = await _sut.GetScraperHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<CommonHealthComponentDto>(okResult.Value);
        Assert.Equal("Scrapers", returnedHealth.Name);
    }

    [Fact]
    public async Task GetScraperHealth_WhenInactive_ShouldReturnInactiveStatus()
    {
        var scraperHealth = new CommonHealthComponentDto
        {
            Name = "Scrapers",
            Status = "Inactive",
            Message = "No active scrapers"
        };
        _mockHealthManager.Setup(x => x.GetScraperHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(scraperHealth);

        var result = await _sut.GetScraperHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<CommonHealthComponentDto>(okResult.Value);
        Assert.Equal("Inactive", returnedHealth.Status);
    }

    #endregion

    #region GetDetailedHealth Tests

    [Fact]
    public async Task GetDetailedHealth_ShouldReturnDetailedStatus()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = true,
            OverallStatus = HealthStatus.Healthy,
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetDetailedHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedHealth = Assert.IsType<SystemHealthStatus>(okResult.Value);
        Assert.True(returnedHealth.IsHealthy, "GetDetailedHealth should expose IsHealthy=true when the underlying health check service reports a healthy system");
    }

    [Fact]
    public async Task GetDetailedHealth_WhenFails_ShouldReturn500()
    {
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Health check error"));

        var result = await _sut.GetDetailedHealth();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetDetailedHealth_WhenDegraded_ShouldReturnDegradedStatus()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            OverallStatus = HealthStatus.Degraded,
            CheckTime = DateTime.UtcNow,
            HealthPercentage = 75
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetDetailedHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedHealth = Assert.IsType<SystemHealthStatus>(okResult.Value);
        Assert.Equal(HealthStatus.Degraded, returnedHealth.OverallStatus);
    }

    #endregion

    #region GetServiceHealth Tests

    [Fact]
    public async Task GetServiceHealth_WhenHealthy_ShouldReturnOk()
    {
        var serviceHealth = new MonitoringServiceHealthStatus
        {
            IsHealthy = true,
            ServiceName = "TestService"
        };
        _mockHealthCheckService.Setup(x => x.GetServiceHealthAsync("TestService", It.IsAny<CancellationToken>())).ReturnsAsync(serviceHealth);

        var result = await _sut.GetServiceHealth("TestService");

        var okResult = Assert.IsType<OkObjectResult>(result);
        var returnedHealth = Assert.IsType<MonitoringServiceHealthStatus>(okResult.Value);
        Assert.True(returnedHealth.IsHealthy, "GetServiceHealth must report IsHealthy=true for a service the health check service classified as healthy");
    }

    [Fact]
    public async Task GetServiceHealth_WhenUnhealthy_ShouldReturn503()
    {
        var serviceHealth = new MonitoringServiceHealthStatus
        {
            IsHealthy = false,
            ServiceName = "TestService",
            ErrorMessage = "Service unavailable"
        };
        _mockHealthCheckService.Setup(x => x.GetServiceHealthAsync("TestService", It.IsAny<CancellationToken>())).ReturnsAsync(serviceHealth);

        var result = await _sut.GetServiceHealth("TestService");

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetServiceHealth_WhenExceptionThrown_ShouldReturn500()
    {
        _mockHealthCheckService.Setup(x => x.GetServiceHealthAsync("TestService", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service health check failed"));

        var result = await _sut.GetServiceHealth("TestService");

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region GetServiceHealthHistory Tests

    [Fact]
    public async Task GetServiceHealthHistory_ShouldReturnHistory()
    {
        var history = new List<Monitoring.HealthCheckHistory>
        {
            new Monitoring.HealthCheckHistory { CheckTime = DateTime.UtcNow.AddHours(-1), IsHealthy = true },
            new Monitoring.HealthCheckHistory { CheckTime = DateTime.UtcNow, IsHealthy = true }
        };
        _mockHealthCheckService.Setup(x => x.GetHealthHistoryAsync("TestService", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(history);

        var result = await _sut.GetServiceHealthHistory("TestService", 24);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetServiceHealthHistory_WithMaxHours_ShouldLimitToOneWeek()
    {
        var history = new List<Monitoring.HealthCheckHistory>();
        _mockHealthCheckService.Setup(x => x.GetHealthHistoryAsync("TestService", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(history);

        var result = await _sut.GetServiceHealthHistory("TestService", 200); // More than 168 hours

        var okResult = Assert.IsType<OkObjectResult>(result);
        // Verify the service was called with max 168 hours
        _mockHealthCheckService.Verify(
            x => x.GetHealthHistoryAsync("TestService", TimeSpan.FromHours(168), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetServiceHealthHistory_WhenFails_ShouldReturn500()
    {
        _mockHealthCheckService.Setup(x => x.GetHealthHistoryAsync("TestService", It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("History retrieval failed"));

        var result = await _sut.GetServiceHealthHistory("TestService", 24);

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region GetSystemHealth Tests

    [Fact]
    public async Task GetSystemHealth_ShouldReturnSystemHealthDto()
    {
        var systemHealth = new SystemHealthDto
        {
            Status = "Healthy",
            OverallStatus = "Healthy"
        };
        _mockHealthManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetSystemHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<SystemHealthDto>(okResult.Value);
        Assert.Equal("Healthy", returnedHealth.Status);
    }

    [Fact]
    public async Task GetSystemHealth_WhenUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var systemHealth = new SystemHealthDto
        {
            Status = "Unhealthy",
            OverallStatus = "Unhealthy"
        };
        _mockHealthManager.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetSystemHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<SystemHealthDto>(okResult.Value);
        Assert.Equal("Unhealthy", returnedHealth.Status);
    }

    #endregion

    #region GetDatabaseHealth Tests

    [Fact]
    public async Task GetDatabaseHealth_ShouldReturnHealthStatus()
    {
        var dbHealth = new CommonHealthComponentDto
        {
            Name = "Database",
            Status = "Connected"
        };
        _mockHealthManager.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dbHealth);

        var result = await _sut.GetDatabaseHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<CommonHealthComponentDto>(okResult.Value);
        Assert.Equal("Database", returnedHealth.Name);
    }

    [Fact]
    public async Task GetDatabaseHealth_WhenUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var dbHealth = new CommonHealthComponentDto
        {
            Name = "Database",
            Status = "Disconnected",
            Message = "Connection failed"
        };
        _mockHealthManager.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dbHealth);

        var result = await _sut.GetDatabaseHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<CommonHealthComponentDto>(okResult.Value);
        Assert.Equal("Disconnected", returnedHealth.Status);
    }

    #endregion

    #region GetDatabaseDiagnostics Tests

    [Fact]
    public async Task GetDatabaseDiagnostics_ShouldReturnDiagnostics()
    {
        var dbHealth = new CommonHealthComponentDto
        {
            Name = "Database",
            Status = "Connected"
        };
        _mockHealthManager.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(dbHealth);

        var result = await _sut.GetDatabaseDiagnostics();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetDatabaseDiagnostics_WhenFails_ShouldReturn500()
    {
        _mockHealthManager.Setup(x => x.GetDatabaseHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetDatabaseDiagnostics();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region SeedDatabase Tests

    [Fact]
    public async Task SeedDatabase_ShouldReturnSuccessStatus()
    {
        _mockDatabaseSeedService.Setup(x => x.EnsureDatabaseCreatedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockDatabaseSeedService.Setup(x => x.SeedTestDataAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockDatabaseSeedService.Setup(x => x.GetBoatCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(100);
        _mockDatabaseSeedService.Setup(x => x.GetFavoriteCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(50);

        var result = await _sut.SeedDatabase();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task SeedDatabase_WhenDatabaseAlreadyExists_ShouldReturnSuccess()
    {
        _mockDatabaseSeedService.Setup(x => x.EnsureDatabaseCreatedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _mockDatabaseSeedService.Setup(x => x.SeedTestDataAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockDatabaseSeedService.Setup(x => x.GetBoatCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(100);
        _mockDatabaseSeedService.Setup(x => x.GetFavoriteCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(50);

        var result = await _sut.SeedDatabase();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task SeedDatabase_WhenFails_ShouldReturn500()
    {
        _mockDatabaseSeedService.Setup(x => x.EnsureDatabaseCreatedAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Seed failed"));

        var result = await _sut.SeedDatabase();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task SeedDatabase_WhenSeedTestDataFails_ShouldReturn500()
    {
        _mockDatabaseSeedService.Setup(x => x.EnsureDatabaseCreatedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _mockDatabaseSeedService.Setup(x => x.SeedTestDataAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Seed test data failed"));

        var result = await _sut.SeedDatabase();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion
}
