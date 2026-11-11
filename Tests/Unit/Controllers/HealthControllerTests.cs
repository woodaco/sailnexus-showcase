using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using SailNexus.Controllers.Health;
using Xunit;
using IHealthCheckService = SailNexus.Monitoring.IHealthCheckService;
using SailNexus.Monitoring;
using AnalyticsMonitoringServiceHealthStatus = SailNexus.Monitoring.MonitoringServiceHealthStatus;
using SystemHealthStatus = SailNexus.DTOs.Analytics.SystemHealthStatus;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Covers the anonymous container-probe surface on HealthController:
/// GetHealth (/), GetReadiness (/ready), GetLiveness (/live), GetBootStatus
/// (/boot). Other admin-only diagnostics live on
/// HealthDiagnosticsControllerTests, HealthExternalServicesControllerTests,
/// and HealthLlmControllerTests after the T-0687 partial-class split.
/// </summary>
public class HealthControllerTests : TestBase
{
    private readonly Mock<IHealthCheckService> _mockHealthCheckService;
    private readonly Mock<ILogger<HealthController>> _mockLogger;
    private readonly HealthController _sut;

    public HealthControllerTests()
    {
        _mockHealthCheckService = new Mock<IHealthCheckService>();
        _mockLogger = CreateMockLogger<HealthController>();

        _sut = new HealthController(
            _mockHealthCheckService.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetHealth Tests

    [Fact]
    public async Task GetHealth_WhenSystemHealthy_ShouldReturnOk()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = true,
            OverallStatus = HealthStatus.Healthy,
            CheckTime = DateTime.UtcNow,
            ResponseTime = TimeSpan.FromMilliseconds(50)
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetHealth_WhenSystemDegraded_ShouldReturnOk()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            OverallStatus = HealthStatus.Degraded,
            CheckTime = DateTime.UtcNow,
            ResponseTime = TimeSpan.FromMilliseconds(100)
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetHealth_WhenSystemUnhealthy_ShouldReturn503()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            OverallStatus = HealthStatus.Unhealthy,
            CheckTime = DateTime.UtcNow,
            ErrorMessage = "Database unavailable",
            HealthPercentage = 50
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetHealth();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetHealth_WhenExceptionThrown_ShouldReturn500()
    {
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Health check error"));

        var result = await _sut.GetHealth();

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region GetReadiness Tests

    [Fact]
    public async Task GetReadiness_WhenAllServicesHealthy_ShouldReturnReady()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = true,
            ServiceStatuses = new Dictionary<string, AnalyticsMonitoringServiceHealthStatus>
            {
                { "Database", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = true } },
                { "Scrapers", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = true } }
            },
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetReadiness_WhenUnclassifiedServiceUnhealthy_ShouldReturn503()
    {
        // A check that never set its level defaults to Unknown and keeps gating.
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            ServiceStatuses = new Dictionary<string, AnalyticsMonitoringServiceHealthStatus>
            {
                { "Database", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = true } },
                { "Scrapers", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = false } }
            },
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetReadiness_WhenOnlyOptionalServicesUnhealthy_ShouldReturnReady()
    {
        // No LLM server is a degraded instance, not an unready one: every
        // non-AI request still works, so the load balancer must keep routing.
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            ServiceStatuses = new Dictionary<string, AnalyticsMonitoringServiceHealthStatus>
            {
                { "Database", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = true, Level = ServiceHealthLevel.Critical } },
                { "llm", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = false, Level = ServiceHealthLevel.Optional } },
                { "Scrapers", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = false, Level = ServiceHealthLevel.Important } }
            },
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var okResult = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(okResult.Value);
        Assert.Contains("\"degradedServices\":2", json);
        Assert.Contains("ready (degraded)", json);
    }

    [Fact]
    public async Task GetReadiness_WhenCriticalServiceUnhealthy_ShouldReturn503()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = false,
            ServiceStatuses = new Dictionary<string, AnalyticsMonitoringServiceHealthStatus>
            {
                { "Database", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = false, Level = ServiceHealthLevel.Critical } },
                { "llm", new AnalyticsMonitoringServiceHealthStatus { IsHealthy = false, Level = ServiceHealthLevel.Optional } }
            },
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetReadiness_WhenNoServices_ShouldReturnReady()
    {
        var systemHealth = new SystemHealthStatus
        {
            IsHealthy = true,
            ServiceStatuses = new Dictionary<string, AnalyticsMonitoringServiceHealthStatus>(),
            CheckTime = DateTime.UtcNow
        };
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(systemHealth);

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetReadiness_WhenExceptionThrown_ShouldReturn500()
    {
        _mockHealthCheckService.Setup(x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Readiness check failed"));

        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = true });

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    [Fact]
    public async Task GetReadiness_WhenMigrationsPending_ShouldReturn503BeforeProbing()
    {
        // The migration gate must short-circuit BEFORE the service-discovery
        // sweep — otherwise we'd waste 3 HTTP probes per healthcheck poll
        // during the multi-minute SQL master-DB upgrade window.
        var result = await _sut.GetReadiness(new FakeMigrationReadySignal { IsReady = false });

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusCodeResult.StatusCode);
        // Confirm we didn't even hit the probe path.
        _mockHealthCheckService.Verify(
            x => x.GetSystemHealthAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    #endregion

    #region GetLiveness Tests

    /// <summary>
    /// Test double that flips the gate without spinning up the real
    /// <see cref="Program.MigrationReadySignal"/> (which exposes
    /// <c>IsReady</c> via TaskCompletionSource — slightly less ergonomic
    /// to drive in tests).
    /// </summary>
    private sealed class FakeMigrationReadySignal : Program.IMigrationReadySignal
    {
        public bool IsReady { get; set; } = true;
        public Task WaitAsync(CancellationToken ct = default) =>
            IsReady ? Task.CompletedTask : new TaskCompletionSource<bool>().Task;
    }

    [Fact]
    public void GetLiveness_WhenMigrationsApplied_ShouldReturnAlive()
    {
        var migrations = new FakeMigrationReadySignal { IsReady = true };

        var result = _sut.GetLiveness(migrations);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public void GetLiveness_WhenMigrationsPending_ShouldReturn503()
    {
        var migrations = new FakeMigrationReadySignal { IsReady = false };

        var result = _sut.GetLiveness(migrations);

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusResult.StatusCode);
    }

    #endregion
}
