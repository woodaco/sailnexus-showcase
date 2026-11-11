using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Configuration;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using Xunit;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Discovery + bulk-health endpoints on <see cref="LlmServerDiscoveryController"/>.
/// Split out of the legacy partial-class <c>LlmServerControllerTests</c>
/// by T-0687.
/// </summary>
public class LlmServerDiscoveryControllerTests : TestBase
{
    private readonly Mock<ILlmServerManager> _mockLlmServers;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<ILlmModelAutoConfigurator> _mockAutoConfigurator;
    private readonly Mock<ILlmModelDiscoveryService> _mockModelDiscovery;
    private readonly Mock<ILlmEmbeddingDimensionDetector> _mockDimensionDetector;
    private readonly Mock<ILlmServerHealthProbe> _mockHealthProbe;
    private readonly Mock<ILlmServerBroadcaster> _mockBroadcaster;
    private readonly Mock<ILogger<LlmServerDiscoveryController>> _mockLogger;
    private readonly LlmServerDiscoveryController _sut;

    public LlmServerDiscoveryControllerTests()
    {
        _mockLlmServers = new Mock<ILlmServerManager>();
        _mockConfiguration = new Mock<IConfiguration>();
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockAutoConfigurator = new Mock<ILlmModelAutoConfigurator>();
        _mockModelDiscovery = new Mock<ILlmModelDiscoveryService>();
        _mockDimensionDetector = new Mock<ILlmEmbeddingDimensionDetector>();
        _mockHealthProbe = new Mock<ILlmServerHealthProbe>();
        _mockBroadcaster = new Mock<ILlmServerBroadcaster>();
        _mockLogger = CreateMockLogger<LlmServerDiscoveryController>();

        _mockConfiguration.Setup(x => x["PythonScraperService:ApiKey"]).Returns("test-api-key");
        _mockConfiguration.Setup(x => x["PythonScraperService:BaseUrl"]).Returns("http://localhost:8000");
        var pythonClient = new PythonScraperHttpClient(_mockHttpClientFactory.Object, _mockConfiguration.Object);

        _sut = new LlmServerDiscoveryController(
            _mockLlmServers.Object,
            pythonClient,
            _mockAutoConfigurator.Object,
            _mockModelDiscovery.Object,
            _mockDimensionDetector.Object,
            _mockHealthProbe.Object,
            _mockBroadcaster.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region AddDiscoveredServers Tests

    [Fact]
    public async Task AddDiscoveredServers_WithEmptyList_ShouldReturnBadRequest()
    {
        var servers = new List<AddDiscoveredServerRequest>();

        var result = await _sut.AddDiscoveredServers(servers);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task AddDiscoveredServers_WithNullList_ShouldReturnBadRequest()
    {
        var result = await _sut.AddDiscoveredServers(null!);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task AddDiscoveredServers_WithValidServers_ShouldAddServers()
    {
        var serverRequests = new List<AddDiscoveredServerRequest>
        {
            new AddDiscoveredServerRequest
            {
                Name = "Discovered 1",
                Url = "http://192.168.10.100:1234",
                ServerVersion = "0.1.0",
                AvailableModels = new List<string> { "llama3:8b" }
            }
        };

        var addedServers = new List<LlmServer>
        {
            new LlmServer
            {
                Id = 1,
                Name = "Discovered 1",
                Url = "http://192.168.10.100:1234",
                LoadedModels = "llama3:8b"
            }
        };

        _mockLlmServers.Setup(x => x.AddDiscoveredServersAsync(serverRequests, It.IsAny<CancellationToken>()))
            .ReturnsAsync(addedServers);

        var result = await _sut.AddDiscoveredServers(serverRequests);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var apiResponse = Assert.IsType<ApiResponse<List<LlmServerDto>>>(okResult.Value);
        Assert.True(apiResponse.Success);
        var returnedServers = apiResponse.Data!;
        Assert.Single(returnedServers);
        Assert.Equal("Discovered 1", returnedServers[0].Name);
        _mockBroadcaster.Verify(b => b.BroadcastConfigurationChangeAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion
}
