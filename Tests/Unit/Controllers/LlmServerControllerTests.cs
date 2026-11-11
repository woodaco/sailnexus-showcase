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
/// Core CRUD on the LLM-server pool — list / get / create / update /
/// delete. Discovery, runtime operations, and per-server model configs
/// have their own test classes (<see cref="LlmServerDiscoveryControllerTests"/>,
/// <see cref="LlmServerOperationsControllerTests"/>,
/// <see cref="LlmServerModelsControllerTests"/>) since the T-0687
/// partial-class split turned them into separate controllers.
/// </summary>
public class LlmServerControllerTests : TestBase
{
    private readonly Mock<ILlmServerManager> _mockLlmServers;
    private readonly Mock<ILlmServerBroadcaster> _mockBroadcaster;
    private readonly Mock<ILogger<LlmServerController>> _mockLogger;
    private readonly LlmServerController _sut;

    public LlmServerControllerTests()
    {
        _mockLlmServers = new Mock<ILlmServerManager>();
        _mockBroadcaster = new Mock<ILlmServerBroadcaster>();
        _mockLogger = CreateMockLogger<LlmServerController>();

        _sut = new LlmServerController(
            _mockLlmServers.Object,
            _mockBroadcaster.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetAllServers Tests

    [Fact]
    public async Task GetAllServers_ShouldReturnListOfServers()
    {
        var servers = new List<LlmServer>
        {
            new LlmServer { Id = 1, Name = "Server 1", Url = LlmDefaults.LocalLlmUrl },
            new LlmServer { Id = 2, Name = "Server 2", Url = "http://localhost:1235" }
        };
        _mockLlmServers.Setup(x => x.GetAllLlmServersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(servers);

        var result = await _sut.GetAllServers();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<LlmServerDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
    }

    [Fact]
    public async Task GetAllServers_ShouldReturnServersOrderedByPriority()
    {
        var servers = new List<LlmServer>
        {
            new LlmServer { Id = 1, Name = "Server High Priority", Url = "http://localhost:1235", Priority = 1 },
            new LlmServer { Id = 2, Name = "Server Low Priority", Url = LlmDefaults.LocalLlmUrl, Priority = 10 }
        };
        _mockLlmServers.Setup(x => x.GetAllLlmServersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(servers);

        var result = await _sut.GetAllServers();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<LlmServerDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Equal(2, paged.Items.Count);
        Assert.Equal("Server High Priority", paged.Items[0].Name);
    }

    [Fact]
    public async Task GetAllServers_WhenEmpty_ShouldReturnEmptyList()
    {
        _mockLlmServers.Setup(x => x.GetAllLlmServersAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LlmServer>());

        var result = await _sut.GetAllServers();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<PagedResult<LlmServerDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var paged = apiResponse.Data!;
        Assert.Empty(paged.Items);
    }

    #endregion

    #region GetServer Tests

    [Fact]
    public async Task GetServer_WithValidId_ShouldReturnServer()
    {
        var server = new LlmServer
        {
            Id = 1,
            Name = "Test Server",
            Url = LlmDefaults.LocalLlmUrl,
            Priority = 1,
            Weight = 100,
            IsEnabled = true,
            HealthStatus = LlmServerHealthStatus.Healthy
        };
        _mockLlmServers.Setup(x => x.GetLlmServerAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(server);

        var result = await _sut.GetServer(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServer = apiResponse.Data!;
        Assert.Equal("Test Server", returnedServer.Name);
        Assert.Equal(LlmDefaults.LocalLlmUrl, returnedServer.Url);
        Assert.Equal("Healthy", returnedServer.HealthStatus);
    }

    [Fact]
    public async Task GetServer_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockLlmServers.Setup(x => x.GetLlmServerAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LlmServer?)null);

        var result = await _sut.GetServer(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion

    #region CreateServer Tests

    [Fact]
    public async Task CreateServer_WithValidRequest_ShouldReturnCreatedServer()
    {
        var request = new CreateLlmServerRequest
        {
            Name = "New Server",
            Url = LlmDefaults.LocalLlmUrl,
            Priority = 1,
            Weight = 100,
            MaxConcurrentRequests = 5,
            IsEnabled = true
        };

        var createdServer = new LlmServer
        {
            Id = 1,
            Name = "New Server",
            Url = LlmDefaults.LocalLlmUrl,
            Priority = 1,
            Weight = 100,
            MaxConcurrentRequests = 5,
            IsEnabled = true,
            HealthStatus = LlmServerHealthStatus.Unknown
        };

        _mockLlmServers.Setup(x => x.LlmServerUrlExistsAsync(request.Url, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _mockLlmServers.Setup(x => x.CreateLlmServerAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(createdServer);

        var result = await _sut.CreateServer(request);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(createdResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServer = apiResponse.Data!;
        Assert.Equal("New Server", returnedServer.Name);
        Assert.Equal(LlmDefaults.LocalLlmUrl, returnedServer.Url);
        Assert.Equal("Unknown", returnedServer.HealthStatus);
        _mockBroadcaster.Verify(b => b.BroadcastConfigurationChangeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateServer_WithEmptyUrl_ShouldReturnBadRequest()
    {
        var request = new CreateLlmServerRequest { Name = "New Server", Url = "" };

        var result = await _sut.CreateServer(request);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(badRequestResult.Value);
        Assert.False(apiResponse.Success);
        Assert.Contains("URL is required", apiResponse.Error!.Message);
    }

    [Fact]
    public async Task CreateServer_WithInvalidUrlFormat_ShouldReturnBadRequest()
    {
        var request = new CreateLlmServerRequest { Name = "New Server", Url = "not-a-valid-url" };

        var result = await _sut.CreateServer(request);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(badRequestResult.Value);
        Assert.False(apiResponse.Success);
        Assert.Contains("Invalid URL format", apiResponse.Error!.Message);
    }

    [Fact]
    public async Task CreateServer_WithEmptyName_ShouldReturnBadRequest()
    {
        var request = new CreateLlmServerRequest { Name = "", Url = LlmDefaults.LocalLlmUrl };

        var result = await _sut.CreateServer(request);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(badRequestResult.Value);
        Assert.False(apiResponse.Success);
        Assert.Contains("Name is required", apiResponse.Error!.Message);
    }

    [Fact]
    public async Task CreateServer_WithDuplicateUrl_ShouldReturnBadRequest()
    {
        var request = new CreateLlmServerRequest { Name = "New Server", Url = LlmDefaults.LocalLlmUrl };

        _mockLlmServers.Setup(x => x.LlmServerUrlExistsAsync(request.Url, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.CreateServer(request);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(badRequestResult.Value);
        Assert.False(apiResponse.Success);
        Assert.Contains("already exists", apiResponse.Error!.Message);
    }

    #endregion

    #region UpdateServer Tests

    [Fact]
    public async Task UpdateServer_WithValidRequest_ShouldReturnUpdatedServer()
    {
        var request = new UpdateLlmServerRequest { Name = "Updated Server", Priority = 2, Weight = 200 };

        var updatedServer = new LlmServer
        {
            Id = 1,
            Name = "Updated Server",
            Url = LlmDefaults.LocalLlmUrl,
            Priority = 2,
            Weight = 200,
            IsEnabled = true
        };

        _mockLlmServers.Setup(x => x.UpdateLlmServerAsync(1, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(updatedServer);

        var result = await _sut.UpdateServer(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServer = apiResponse.Data!;
        Assert.Equal("Updated Server", returnedServer.Name);
        Assert.Equal(2, returnedServer.Priority);
        Assert.Equal(200, returnedServer.Weight);
    }

    [Fact]
    public async Task UpdateServer_WithNonExistentId_ShouldReturnNotFound()
    {
        var request = new UpdateLlmServerRequest { Name = "Updated" };

        _mockLlmServers.Setup(x => x.UpdateLlmServerAsync(999, request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.UpdateServer(999, request);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task UpdateServer_WithEmptyUrl_ShouldReturnBadRequest()
    {
        var request = new UpdateLlmServerRequest { Url = "" };

        var result = await _sut.UpdateServer(1, request);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task UpdateServer_WithDuplicateUrl_ShouldReturnBadRequest()
    {
        var request = new UpdateLlmServerRequest { Url = LlmDefaults.LocalLlmUrl };

        _mockLlmServers.Setup(x => x.LlmServerUrlExistsAsync(request.Url, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.UpdateServer(2, request);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    #endregion

    #region DeleteServer Tests

    [Fact]
    public async Task DeleteServer_WithValidId_ShouldReturnNoContent()
    {
        _mockLlmServers.Setup(x => x.DeleteLlmServerAsync(1, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.DeleteServer(1);

        Assert.IsType<NoContentResult>(result);
        _mockBroadcaster.Verify(b => b.BroadcastConfigurationChangeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteServer_WithNonExistentId_ShouldReturnNotFound()
    {
        _mockLlmServers.Setup(x => x.DeleteLlmServerAsync(999, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.DeleteServer(999);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    #endregion
}
