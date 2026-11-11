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
/// Per-server model-binding tests for <see cref="LlmServerModelsController"/>:
/// model config CRUD + tuning, list-mode toggling, sync. Split out of the
/// legacy partial-class <c>LlmServerControllerTests</c> by T-0687.
/// </summary>
public class LlmServerModelsControllerTests : TestBase
{
    private readonly Mock<ILlmServerManager> _mockLlmServers;
    private readonly Mock<ILlmServerModelManager> _mockLlmServerModels;
    private readonly Mock<ILlmServerHealthProbe> _mockHealthProbe;
    private readonly Mock<ILlmServerBroadcaster> _mockBroadcaster;
    private readonly Mock<ILogger<LlmServerModelsController>> _mockLogger;
    private readonly LlmServerModelsController _sut;

    public LlmServerModelsControllerTests()
    {
        _mockLlmServers = new Mock<ILlmServerManager>();
        _mockLlmServerModels = new Mock<ILlmServerModelManager>();
        _mockHealthProbe = new Mock<ILlmServerHealthProbe>();
        _mockBroadcaster = new Mock<ILlmServerBroadcaster>();
        _mockLogger = CreateMockLogger<LlmServerModelsController>();

        _sut = new LlmServerModelsController(
            _mockLlmServers.Object,
            _mockLlmServerModels.Object,
            _mockHealthProbe.Object,
            _mockBroadcaster.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetServerModels Tests

    [Fact]
    public async Task GetServerModels_WithValidServerId_ShouldReturnModelConfigs()
    {
        var server = new LlmServer { Id = 1, Name = "Server", Url = LlmDefaults.LocalLlmUrl };
        var configs = new List<LlmServerModelConfig>
        {
            new LlmServerModelConfig { Id = 1, ServerId = 1, ModelName = "llama3:8b", Priority = 1 },
            new LlmServerModelConfig { Id = 2, ServerId = 1, ModelName = "nomic-embed-text", Priority = 2 }
        };

        _mockLlmServers.Setup(x => x.GetLlmServerAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(server);
        _mockLlmServerModels.Setup(x => x.GetServerModelConfigsAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(configs);

        var result = await _sut.GetServerModels(1);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<LlmServerModelConfigDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedConfigs = apiResponse.Data!;
        Assert.Equal(2, returnedConfigs.Count);
        Assert.Equal("llama3:8b", returnedConfigs[0].ModelName);
    }

    [Fact]
    public async Task GetServerModels_WithNonExistentServerId_ShouldReturnNotFound()
    {
        _mockLlmServers.Setup(x => x.GetLlmServerAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((LlmServer?)null);

        var result = await _sut.GetServerModels(999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion

    #region AddServerModel Tests

    [Fact]
    public async Task AddServerModel_WithValidRequest_ShouldReturnCreatedModel()
    {
        var request = new CreateModelConfigRequest
        {
            ModelName = "llama3:8b",
            ModelType = "TextGeneration",
            ListMode = "Whitelist",
            IsEnabled = true,
            Priority = 1
        };

        var config = new LlmServerModelConfig
        {
            Id = 1,
            ServerId = 1,
            ModelName = "llama3:8b",
            ModelType = LlmModelType.TextGeneration,
            ListMode = LlmModelListMode.Whitelist,
            IsEnabled = true,
            Priority = 1
        };

        _mockLlmServerModels.Setup(x => x.AddServerModelConfigAsync(1, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(config);

        var result = await _sut.AddServerModel(1, request);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerModelConfigDto>>(createdResult.Value);
        Assert.True(apiResponse.Success);
        var returnedConfig = apiResponse.Data!;
        Assert.Equal("llama3:8b", returnedConfig.ModelName);
        Assert.Equal("TextGeneration", returnedConfig.ModelType);
        _mockBroadcaster.Verify(b => b.BroadcastConfigurationChangeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddServerModel_WithDuplicateModelName_ShouldReturnBadRequest()
    {
        var request = new CreateModelConfigRequest { ModelName = "llama3:8b" };

        _mockLlmServerModels.Setup(x => x.AddServerModelConfigAsync(1, request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Model config already exists"));

        var result = await _sut.AddServerModel(1, request);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    #endregion

    #region DeleteServerModel Tests

    [Fact]
    public async Task DeleteServerModel_WithValidIds_ShouldReturnOk()
    {
        _mockLlmServerModels.Setup(x => x.DeleteServerModelConfigAsync(1, 1, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _sut.DeleteServerModel(1, 1);

        Assert.IsType<OkObjectResult>(result.Result);
        _mockBroadcaster.Verify(b => b.BroadcastConfigurationChangeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteServerModel_WithNonExistentConfig_ShouldReturnNotFound()
    {
        _mockLlmServerModels.Setup(x => x.DeleteServerModelConfigAsync(1, 999, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.DeleteServerModel(1, 999);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion

    #region UpdateServerListMode Tests

    [Fact]
    public async Task UpdateServerListMode_ShouldUpdateWhitelistAndBlacklist()
    {
        var request = new UpdateServerListModeRequest
        {
            UseModelWhitelist = true,
            UseModelBlacklist = true
        };

        var server = new LlmServer
        {
            Id = 1,
            Name = "Server",
            Url = LlmDefaults.LocalLlmUrl,
            UseModelWhitelist = true,
            UseModelBlacklist = true
        };

        _mockLlmServerModels.Setup(x => x.UpdateServerListModeAsync(1, request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(server);

        var result = await _sut.UpdateServerListMode(1, request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<LlmServerDto>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServer = apiResponse.Data!;
        Assert.True(returnedServer.UseModelWhitelist, "UpdateServerListMode should enable whitelist when request flag is true");
        Assert.True(returnedServer.UseModelBlacklist, "UpdateServerListMode should enable blacklist when request flag is true");
    }

    [Fact]
    public async Task UpdateServerListMode_WithNonExistentId_ShouldReturnNotFound()
    {
        var request = new UpdateServerListModeRequest { UseModelWhitelist = true };

        _mockLlmServerModels.Setup(x => x.UpdateServerListModeAsync(999, request, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException());

        var result = await _sut.UpdateServerListMode(999, request);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    #endregion
}
