using Moq;
using Moq.Protected;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure;
using SailNexus.Managers.Concrete.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Services.Integration;
using System.Net;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for <see cref="SemanticAnalysisOrchestrator"/> (T-0688 split
/// from the SemanticIntelligenceManager god-class). Retargets the
/// trigger-side tests against the new narrow impl.
/// </summary>
public class SemanticAnalysisOrchestratorTests : TestBase
{
    private readonly Mock<HttpMessageHandler> _mockHttpMessageHandler = new();
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<ISemanticPoller> _mockPoller = new();
    private readonly Mock<ILogger<SemanticAnalysisOrchestrator>> _mockLogger;
    private readonly SemanticAnalysisOrchestrator _sut;

    public SemanticAnalysisOrchestratorTests()
    {
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockLogger = CreateMockLogger<SemanticAnalysisOrchestrator>();

        var httpClient = new HttpClient(_mockHttpMessageHandler.Object)
        {
            BaseAddress = new Uri("http://localhost:8001")
        };
        _mockHttpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var pythonClient = new PythonScraperHttpClient(_mockHttpClientFactory.Object, CreateConfiguration());

        _sut = new SemanticAnalysisOrchestrator(pythonClient, _mockPoller.Object, _mockLogger.Object);
    }

    [Fact]
    public async Task TriggerSemanticAnalysisAsync_WithValidRequest_ShouldTriggerAnalysis()
    {
        var request = new TriggerSemanticAnalysisRequest
        {
            ScraperId = 1,
            ScraperRunId = 100,
            AnalysisTypes = new List<string> { "comprehensive-analysis" }
        };

        SetupHttpResponse(HttpStatusCode.OK, new { success = true });

        var result = await _sut.TriggerSemanticAnalysisAsync(request);

        Assert.NotNull(result);
        Assert.True(result.Success, $"Expected Success=true on HTTP 200; got Success={result.Success}, FailedAnalyses=[{string.Join(",", result.FailedAnalyses)}]");
        Assert.Contains("comprehensive-analysis", result.TriggeredAnalyses);
        Assert.Empty(result.FailedAnalyses);
        Assert.Single(result.TriggeredAnalyses);
    }

    [Fact]
    public async Task TriggerSemanticAnalysisAsync_WhenHttpFails_ShouldReportFailure()
    {
        var request = new TriggerSemanticAnalysisRequest
        {
            ScraperId = 1,
            AnalysisTypes = new List<string> { "market-intelligence" }
        };

        SetupHttpResponse(HttpStatusCode.InternalServerError, new { error = "Service unavailable" });

        var result = await _sut.TriggerSemanticAnalysisAsync(request);

        Assert.NotNull(result);
        Assert.False(result.Success, "Expected Success=false when Python service returns HTTP 500");
        Assert.Contains("market-intelligence", result.FailedAnalyses);
        Assert.DoesNotContain("market-intelligence", result.TriggeredAnalyses);
    }

    [Fact]
    public async Task TriggerSemanticAnalysisAsync_WithMultipleTypes_ShouldTriggerAll()
    {
        var request = new TriggerSemanticAnalysisRequest
        {
            ScraperId = 1,
            AnalysisTypes = new List<string> { "clustering", "trend-analysis", "recommendations" }
        };

        SetupHttpResponse(HttpStatusCode.OK, new { success = true });

        var result = await _sut.TriggerSemanticAnalysisAsync(request);

        Assert.True(result.Success, $"Expected Success=true for batch trigger; FailedAnalyses=[{string.Join(",", result.FailedAnalyses)}]");
        Assert.Equal(3, result.TriggeredAnalyses.Count);
        Assert.Contains("clustering", result.TriggeredAnalyses);
        Assert.Contains("trend-analysis", result.TriggeredAnalyses);
        Assert.Contains("recommendations", result.TriggeredAnalyses);
        Assert.Empty(result.FailedAnalyses);
    }

    private static IConfiguration CreateConfiguration()
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PythonScraperService:BaseUrl"] = "http://localhost:8001",
                ["PythonScraperService:ApiKey"] = "test-api-key",
            })
            .Build();

    private void SetupHttpResponse(HttpStatusCode statusCode, object content)
    {
        var responseMessage = new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(JsonSerializer.Serialize(content))
        };

        _mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(responseMessage);
    }
}
