using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Constants;
using SailNexus.Controllers.Configuration;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using Xunit;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Per-server runtime operations on <see cref="LlmServerOperationsController"/>:
/// test-connection, metrics ingest, maintenance toggle, batch health,
/// for-python listing. Split out of the legacy partial-class
/// <c>LlmServerControllerTests</c> by T-0687.
/// </summary>
public class LlmServerOperationsControllerTests : TestBase
{
    private readonly Mock<ILlmServerManager> _mockLlmServers;
    private readonly Mock<ILlmServerHealthProbe> _mockHealthProbe;
    private readonly Mock<ILlmServerBroadcaster> _mockBroadcaster;
    private readonly Mock<ILogger<LlmServerOperationsController>> _mockLogger;
    private readonly LlmServerOperationsController _sut;

    public LlmServerOperationsControllerTests()
    {
        _mockLlmServers = new Mock<ILlmServerManager>();
        _mockHealthProbe = new Mock<ILlmServerHealthProbe>();
        _mockBroadcaster = new Mock<ILlmServerBroadcaster>();
        _mockLogger = CreateMockLogger<LlmServerOperationsController>();

        _sut = new LlmServerOperationsController(
            _mockLlmServers.Object,
            _mockHealthProbe.Object,
            _mockBroadcaster.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region TestServerConnection Tests

    [Fact]
    public async Task TestServerConnection_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockLlmServers.Setup(x => x.GetLlmServerAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LlmServer?)null);

        var result = await _sut.TestServerConnection(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion

    #region UpdateServerMetrics Tests

    [Fact]
    public async Task UpdateServerMetrics_WithValidApiKey_ShouldUpdateMetrics()
    {
        var request = new UpdateLlmServerMetricsRequest
        {
            HealthStatus = "Healthy",
            LastResponseTimeMs = 150,
            LastCpuPercent = 45.5,
            LastMemoryPercent = 60.0
        };

        var updatedServer = new LlmServer
        {
            Id = 1,
            Name = "Server",
            Url = LlmDefaults.LocalLlmUrl,
            HealthStatus = LlmServerHealthStatus.Healthy,
            LastResponseTimeMs = 150,
            LastCpuPercent = 45.5,
            LastMemoryPercent = 60.0
        };

        _mockLlmServers.Setup(x => x.UpdateLlmServerMetricsAsync(1, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedServer);

        var result = await _sut.UpdateServerMetrics(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedServer = Assert.IsType<LlmServerDto>(okResult.Value);
        Assert.Equal("Healthy", returnedServer.HealthStatus);
        Assert.Equal(150, returnedServer.LastResponseTimeMs);
        _mockBroadcaster.Verify(b => b.BroadcastMetricsUpdateAsync(updatedServer, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateServerMetrics_WithNonExistentId_ShouldReturnNotFound()
    {
        var request = new UpdateLlmServerMetricsRequest { HealthStatus = "Healthy" };

        _mockLlmServers.Setup(x => x.UpdateLlmServerMetricsAsync(999, request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.UpdateServerMetrics(999, request);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion

    #region GetServersForPython Tests

    [Fact]
    public async Task GetServersForPython_WithValidApiKey_ShouldReturnEnabledServers()
    {
        var servers = new List<LlmServer>
        {
            new LlmServer
            {
                Id = 1,
                Name = "Enabled",
                Url = LlmDefaults.LocalLlmUrl,
                IsEnabled = true,
                HealthStatus = LlmServerHealthStatus.Healthy
            }
        };

        _mockLlmServers.Setup(x => x.GetEnabledLlmServersForPythonAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(servers);

        var result = await _sut.GetServersForPython();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedServers = Assert.IsType<List<LlmServerForPythonDto>>(okResult.Value);
        Assert.Single(returnedServers);
        Assert.Equal("Enabled", returnedServers[0].Name);
    }

    #endregion

    #region BatchUpdateServerHealth Tests

    [Fact]
    public async Task BatchUpdateServerHealth_WithEmptyList_ShouldReturnOkWithZeroUpdates()
    {
        var healthUpdates = new List<BatchHealthUpdateItem>();

        var result = await _sut.BatchUpdateServerHealth(healthUpdates);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var apiResponse = Assert.IsType<ApiResponse<BatchHealthUpdateResponse>>(okResult.Value);
        Assert.True(apiResponse.Success);
        Assert.Equal(0, apiResponse.Data!.Updated);
    }

    [Fact]
    public async Task BatchUpdateServerHealth_ShouldUpdateMetrics()
    {
        var healthUpdates = new List<BatchHealthUpdateItem>
        {
            new BatchHealthUpdateItem
            {
                ServerId = 1,
                HealthStatus = (int)LlmServerHealthStatus.Healthy,
                ResponseTimeMs = 100,
                CpuPercent = 50,
                MemoryPercent = 60,
                LoadedModels = new List<string> { "llama3:8b", "mistral" }
            }
        };

        var server = new LlmServer
        {
            Id = 1,
            Name = "Server",
            Url = LlmDefaults.LocalLlmUrl,
            HealthStatus = LlmServerHealthStatus.Healthy
        };

        _mockLlmServers.Setup(x => x.BatchUpdateServerHealthAsync(healthUpdates, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        _mockLlmServers.Setup(x => x.GetLlmServerAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(server);

        var result = await _sut.BatchUpdateServerHealth(healthUpdates);

        Assert.IsType<OkObjectResult>(result);
        _mockBroadcaster.Verify(b => b.BroadcastMetricsUpdateAsync(server, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region ToggleMaintenanceMode Tests

    [Fact]
    public async Task ToggleMaintenanceMode_ShouldSetToMaintenance_WhenNotInMaintenance()
    {
        var server = new LlmServer
        {
            Id = 1,
            Name = "Server",
            Url = LlmDefaults.LocalLlmUrl,
            HealthStatus = LlmServerHealthStatus.Maintenance
        };

        _mockLlmServers.Setup(x => x.ToggleServerMaintenanceModeAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(server);

        var result = await _sut.ToggleMaintenanceMode(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServer = apiResponse.Data!;
        Assert.Equal("Maintenance", returnedServer.HealthStatus);
    }

    [Fact]
    public async Task ToggleMaintenanceMode_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockLlmServers.Setup(x => x.ToggleServerMaintenanceModeAsync(999, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.ToggleMaintenanceMode(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion
}
