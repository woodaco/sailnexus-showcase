using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Health;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Health;
using Xunit;
using LlmDiagnosticResult = SailNexus.DTOs.Common.LlmDiagnosticResult;
using LlmTestRequest = SailNexus.DTOs.Common.LlmTestRequest;
using LlmTestResponse = SailNexus.DTOs.Common.LlmTestResponse;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Managed-LLM probes split out of the partial HealthController under
/// T-0687: passive status (<c>/llm</c>), test query (<c>/llm/test</c>),
/// full diagnostic (<c>/llm/diagnostic</c>). Narrow DI surface —
/// IHealthManager only — exercised here.
/// </summary>
public class HealthLlmControllerTests : TestBase
{
    private readonly Mock<IHealthManager> _mockHealthManager;
    private readonly Mock<ILogger<HealthLlmController>> _mockLogger;
    private readonly HealthLlmController _sut;

    public HealthLlmControllerTests()
    {
        _mockHealthManager = new Mock<IHealthManager>();
        _mockLogger = CreateMockLogger<HealthLlmController>();

        _sut = new HealthLlmController(
            _mockHealthManager.Object,
            _mockLogger.Object);

        _sut.ControllerContext = MockHelpers.CreateAdminControllerContext();
    }

    #region GetLlmHealth Tests

    [Fact]
    public async Task GetLlmHealth_WhenHealthy_ShouldReturnOk()
    {
        var llmHealth = new LlmHealthStatus
        {
            IsHealthy = true,
            LastChecked = DateTime.UtcNow
        };
        _mockHealthManager.Setup(x => x.GetLlmHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(llmHealth);

        var result = await _sut.GetLlmHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<LlmHealthStatus>(okResult.Value);
        Assert.True(returnedHealth.IsHealthy, "GetLlmHealth must surface IsHealthy=true when the manager reports a healthy LLM");
    }

    [Fact]
    public async Task GetLlmHealth_WhenUnhealthy_ShouldReturnUnhealthyStatus()
    {
        var llmHealth = new LlmHealthStatus
        {
            IsHealthy = false,
            ErrorMessage = "Connection refused",
            LastChecked = DateTime.UtcNow
        };
        _mockHealthManager.Setup(x => x.GetLlmHealthAsync(It.IsAny<CancellationToken>())).ReturnsAsync(llmHealth);

        var result = await _sut.GetLlmHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<LlmHealthStatus>(okResult.Value);
        Assert.False(returnedHealth.IsHealthy, "Manager-reported unhealthy LLM (Connection refused) must propagate IsHealthy=false");
    }

    [Fact]
    public async Task GetLlmHealth_WhenExceptionThrown_ShouldReturnUnhealthyStatus()
    {
        _mockHealthManager.Setup(x => x.GetLlmHealthAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Health check failed"));

        var result = await _sut.GetLlmHealth();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var returnedHealth = Assert.IsType<LlmHealthStatus>(okResult.Value);
        Assert.False(returnedHealth.IsHealthy, "Exception thrown by health manager should be translated into IsHealthy=false rather than propagating");
    }

    #endregion

    #region TestLlmConnection Tests

    [Fact]
    public async Task TestLlmConnection_WithValidRequest_ShouldReturnResponse()
    {
        var testResponse = new LlmTestResponse
        {
            IsHealthy = true,
            Response = "Test response",
            Timestamp = DateTime.UtcNow,
            ResponseTimeMs = 100
        };
        _mockHealthManager.Setup(x => x.TestLlmConnectionAsync(It.IsAny<string>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(testResponse);

        var request = new LlmTestRequest { Query = "Test query", Temperature = 0.7f };

        var result = await _sut.TestLlmConnection(request);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task TestLlmConnection_WhenFails_ShouldReturnFailResponse()
    {
        _mockHealthManager.Setup(x => x.TestLlmConnectionAsync(It.IsAny<string>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("LLM service unavailable"));

        var request = new LlmTestRequest { Query = "Test" };

        var result = await _sut.TestLlmConnection(request);

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task TestLlmConnection_WithDefaultTemperature_ShouldUseDefaultValue()
    {
        var testResponse = new LlmTestResponse
        {
            IsHealthy = true,
            Response = "Test response",
            Timestamp = DateTime.UtcNow,
            ResponseTimeMs = 100
        };
        _mockHealthManager.Setup(x => x.TestLlmConnectionAsync(It.IsAny<string>(), 0.7f, It.IsAny<CancellationToken>()))
            .ReturnsAsync(testResponse);

        var request = new LlmTestRequest { Query = "Test query" }; // Temperature defaults to 0.7f

        var result = await _sut.TestLlmConnection(request);

        var okResult = Assert.IsType<OkObjectResult>(result);
        _mockHealthManager.Verify(x => x.TestLlmConnectionAsync("Test query", 0.7f, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region RunLlmDiagnostic Tests

    [Fact]
    public async Task RunLlmDiagnostic_WhenHealthy_ShouldReturnDiagnostic()
    {
        var diagnostic = new LlmDiagnosticResult
        {
            IsHealthy = true,
            ResponseTimeMs = 200,
            LastSuccessfulQuery = DateTime.UtcNow
        };
        _mockHealthManager.Setup(x => x.RunLlmDiagnosticAsync(It.IsAny<CancellationToken>())).ReturnsAsync(diagnostic);

        var result = await _sut.RunLlmDiagnostic();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task RunLlmDiagnostic_WhenUnhealthy_ShouldReturnUnhealthyDiagnostic()
    {
        var diagnostic = new LlmDiagnosticResult
        {
            IsHealthy = false,
            ResponseTimeMs = 0,
            ErrorMessage = "Service unavailable"
        };
        _mockHealthManager.Setup(x => x.RunLlmDiagnosticAsync(It.IsAny<CancellationToken>())).ReturnsAsync(diagnostic);

        var result = await _sut.RunLlmDiagnostic();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task RunLlmDiagnostic_WhenFails_ShouldReturnFailedDiagnostic()
    {
        _mockHealthManager.Setup(x => x.RunLlmDiagnosticAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Diagnostic failed"));

        var result = await _sut.RunLlmDiagnostic();

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(okResult.Value);
    }

    #endregion
}
