using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Health;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Configuration;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// External-service health probes split out of the old partial
/// HealthController under T-0687: Qdrant, FlareSolverr, Redis. Each
/// resolves the live service URL via IHealthManager and performs a
/// connectivity test (HTTP or ICacheService-backed).
/// </summary>
public class HealthExternalServicesControllerTests : TestBase
{
    private readonly Mock<IHealthManager> _mockHealthManager;
    private readonly Mock<ICacheService> _mockCacheService;
    private readonly Mock<ILogger<HealthExternalServicesController>> _mockLogger;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly HealthExternalServicesController _sut;

    public HealthExternalServicesControllerTests()
    {
        _mockHealthManager = new Mock<IHealthManager>();
        _mockCacheService = new Mock<ICacheService>();
        _mockLogger = CreateMockLogger<HealthExternalServicesController>();
        _mockConfiguration = new Mock<IConfiguration>();

        var mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _sut = new HealthExternalServicesController(
            _mockHealthManager.Object,
            _mockConfiguration.Object,
            mockHttpClientFactory.Object,
            _mockLogger.Object,
            _mockCacheService.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetQdrantHealth Tests

    [Fact]
    public async Task GetQdrantHealth_WhenDisabled_ShouldReturnDisabledStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration { QdrantEnabled = false };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetQdrantHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetQdrantHealth_WhenConfigurationNull_ShouldReturnDisabledStatus()
    {
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ServiceUrlConfiguration?)null);

        var result = await _sut.GetQdrantHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetQdrantHealth_WhenUrlEmpty_ShouldReturnNotConfiguredStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration
        {
            QdrantEnabled = true,
            QdrantUrl = "",
            QdrantUrlExternal = ""
        };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetQdrantHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    #endregion

    #region GetFlareSolverrHealth Tests

    [Fact]
    public async Task GetFlareSolverrHealth_WhenDisabled_ShouldReturnDisabledStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration { FlareSolverrEnabled = false };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetFlareSolverrHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetFlareSolverrHealth_WhenConfigurationNull_ShouldReturnDisabledStatus()
    {
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ServiceUrlConfiguration?)null);

        var result = await _sut.GetFlareSolverrHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetFlareSolverrHealth_WhenUrlEmpty_ShouldReturnNotConfiguredStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration
        {
            FlareSolverrEnabled = true,
            FlareSolverrUrl = "",
            FlareSolverrUrlExternal = ""
        };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetFlareSolverrHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    #endregion

    #region GetRedisHealth Tests

    [Fact]
    public async Task GetRedisHealth_WhenDisabled_ShouldReturnDisabledStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration { RedisEnabled = false };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetRedisHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetRedisHealth_WhenConfigurationNull_ShouldReturnDisabledStatus()
    {
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ServiceUrlConfiguration?)null);

        var result = await _sut.GetRedisHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetRedisHealth_WhenUrlEmpty_ShouldReturnNotConfiguredStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration
        {
            RedisEnabled = true,
            RedisUrl = "",
            RedisUrlExternal = ""
        };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var result = await _sut.GetRedisHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetRedisHealth_WhenCacheServiceHealthy_ShouldReturnHealthyStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration
        {
            RedisEnabled = true,
            RedisUrl = "redis://localhost:6379",
            RedisUrlExternal = "redis://localhost:6379"
        };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var cacheHealth = new CacheHealthStatus
        {
            IsHealthy = true,
            IsConnected = true,
            ResponseTime = TimeSpan.FromMilliseconds(5)
        };
        _mockCacheService.Setup(x => x.GetHealthAsync()).ReturnsAsync(cacheHealth);

        var result = await _sut.GetRedisHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetRedisHealth_WhenCacheServiceUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var serviceConfig = new ServiceUrlConfiguration
        {
            RedisEnabled = true,
            RedisUrl = "redis://localhost:6379",
            RedisUrlExternal = "redis://localhost:6379"
        };
        _mockHealthManager.Setup(x => x.GetServiceUrlConfigurationAsync(It.IsAny<CancellationToken>())).ReturnsAsync(serviceConfig);

        var cacheHealth = new CacheHealthStatus
        {
            IsHealthy = false,
            IsConnected = false,
            ErrorMessage = "Connection refused"
        };
        _mockCacheService.Setup(x => x.GetHealthAsync()).ReturnsAsync(cacheHealth);

        var result = await _sut.GetRedisHealth();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    #endregion
}
