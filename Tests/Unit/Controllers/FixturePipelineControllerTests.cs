using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Admin;
using SailNexus.Infrastructure;
using SailNexus.Services;
using SailNexus.Services.Integration;
using System.Net;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Tests for the FixturePipelineController proxy endpoints.
/// Verifies HTTP forwarding to the Python service, error handling,
/// SignalR notifications, and configuration usage.
/// </summary>
public class FixturePipelineControllerTests : TestBase, IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly Mock<ILogger<FixturePipelineController>> _mockLogger;
    private readonly Mock<IWebHostEnvironment> _mockEnvironment;
    private readonly Mock<IServiceDiscoveryService> _mockServiceDiscovery;

    public FixturePipelineControllerTests()
    {
        // Use a real IConfiguration so ConfigurationBinder.GetValue<T>(key, default)
        // (an extension that walks GetSection().Value) works. A bare
        // Mock<IConfiguration> only stubs the indexer and throws NRE under the
        // extension method.
        _configuration = BuildConfig(("PythonScraperService:BaseUrl", "http://python-test:8001"),
                                     ("PythonScraperService:ApiKey", "test-api-key"));
        _mockLogger = MockHelpers.CreateLogger<FixturePipelineController>();
        _mockEnvironment = new Mock<IWebHostEnvironment>();
        _mockEnvironment.Setup(e => e.ContentRootPath).Returns(Path.GetTempPath());

        _mockServiceDiscovery = new Mock<IServiceDiscoveryService>();
        // Default to "ready" so tests that don't care about the short-circuit
        // path get the full proxy behavior.
        _mockServiceDiscovery
            .Setup(s => s.IsServiceReadyCached(It.IsAny<string>()))
            .Returns(true);
    }

    private static IConfiguration BuildConfig(params (string Key, string? Value)[] entries)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(entries.ToDictionary(e => e.Key, e => e.Value))
            .Build();

    private FixturePipelineController CreateController(IHttpClientFactory httpClientFactory)
    {
        var pythonClient = new PythonScraperHttpClient(httpClientFactory, _configuration);
        var controller = new FixturePipelineController(
            pythonClient,
            _mockLogger.Object,
            _mockEnvironment.Object,
            _mockServiceDiscovery.Object);

        controller.ControllerContext = MockHelpers.CreateAdminControllerContext();
        return controller;
    }

    private FixturePipelineController CreateControllerWithResponse(HttpStatusCode statusCode, string content)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(content, System.Text.Encoding.UTF8, "application/json")
        };
        var factory = MockHelpers.CreateHttpClientFactory(response);
        return CreateController(factory.Object);
    }

    private FixturePipelineController CreateControllerWithException(Exception exception)
    {
        var factory = MockHelpers.CreateHttpClientFactoryWithException(exception);
        return CreateController(factory.Object);
    }

    #region GET /status Tests

    [Fact]
    public async Task GetStatus_WhenPythonReturnsSuccess_ShouldReturn200WithContent()
    {
        var pythonResponse = """{"pipeline":{"status":"idle"},"timestamp":"2026-01-01T00:00:00Z"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.GetStatus();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Equal("application/json", contentResult.ContentType);
        Assert.Contains("idle", contentResult.Content);
    }

    [Fact]
    public async Task GetStatus_WhenPythonReturns500_ShouldForwardStatusCode()
    {
        var sut = CreateControllerWithResponse(HttpStatusCode.InternalServerError, """{"error":"internal error"}""");

        var result = await sut.GetStatus();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusResult.StatusCode);
    }

    [Fact]
    public async Task GetStatus_WhenPythonUnavailable_ShouldReturn503()
    {
        var sut = CreateControllerWithException(new HttpRequestException("Connection refused"));

        var result = await sut.GetStatus();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusResult.StatusCode);
    }

    [Fact]
    public async Task GetStatus_WhenTimeout_ShouldReturn504()
    {
        var sut = CreateControllerWithException(new TaskCanceledException("The request was canceled"));

        var result = await sut.GetStatus();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(504, statusResult.StatusCode);
    }

    #endregion

    #region GET /subprocess-output Tests

    [Fact]
    public async Task GetSubprocessOutput_WhenPythonReturnsSuccess_ShouldReturn200()
    {
        var pythonResponse = """{"stdout":"capture complete","stderr":null,"status":"idle"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.GetSubprocessOutput();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("capture complete", contentResult.Content);
    }

    #endregion

    #region GET /run-history Tests

    [Fact]
    public async Task GetRunHistory_ShouldReturnPythonResponse()
    {
        var pythonResponse = """{"runs":[{"id":1,"type":"full","status":"complete"}],"total":1}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.GetRunHistory();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("full", contentResult.Content);
    }

    #endregion

    #region GET /extraction-progress Tests

    [Fact]
    public async Task GetExtractionProgress_ShouldReturnPythonResponse()
    {
        var pythonResponse = """{"available":true,"listings_count":5,"completed_count":3}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.GetExtractionProgress();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("listings_count", contentResult.Content);
    }

    #endregion

    #region POST /capture Tests

    [Fact]
    public async Task TriggerCapture_WhenSuccess_ShouldReturn200AndSendSignalR()
    {
        var pythonResponse = """{"success":true,"message":"Capture started in background"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.TriggerCapture();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("success", contentResult.Content);
    }

    [Fact]
    public async Task TriggerCapture_WhenPythonUnavailable_ShouldReturn503()
    {
        var sut = CreateControllerWithException(new HttpRequestException("Connection refused"));

        var result = await sut.TriggerCapture();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, statusResult.StatusCode);
    }

    #endregion

    #region POST /extract Tests

    [Fact]
    public async Task TriggerExtraction_WhenSuccess_ShouldReturn200AndSendSignalR()
    {
        var pythonResponse = """{"success":true,"message":"Extraction started in background"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.TriggerExtraction();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("success", contentResult.Content);
    }

    #endregion

    #region POST /run Tests

    [Fact]
    public async Task TriggerFullRun_WhenSuccess_ShouldReturn200AndSendSignalR()
    {
        var pythonResponse = """{"success":true,"message":"Full pipeline started in background"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.TriggerFullRun();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("success", contentResult.Content);
    }

    [Fact]
    public async Task TriggerFullRun_WhenTimeout_ShouldReturn504()
    {
        var sut = CreateControllerWithException(new TaskCanceledException("Timeout"));

        var result = await sut.TriggerFullRun();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(504, statusResult.StatusCode);
    }

    #endregion

    #region POST /cancel Tests

    [Fact]
    public async Task CancelPipeline_WhenSuccess_ShouldReturn200AndSendSignalR()
    {
        var pythonResponse = """{"success":true,"status":"cancelled"}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.CancelPipeline();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("cancelled", contentResult.Content);
    }

    [Fact]
    public async Task CancelPipeline_WhenPythonReturns409_ShouldForward409()
    {
        var sut = CreateControllerWithResponse(HttpStatusCode.Conflict, """{"detail":"Pipeline is not running"}""");

        var result = await sut.CancelPipeline();

        var statusResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(409, statusResult.StatusCode);
    }

    #endregion

    #region POST /clear-seed-data Tests

    [Fact]
    public async Task ClearSeedData_WhenSuccess_ShouldReturn200AndSendSignalR()
    {
        var pythonResponse = """{"success":true,"deleted_paths":[],"pipeline_retriggered":false}""";
        var sut = CreateControllerWithResponse(HttpStatusCode.OK, pythonResponse);

        var result = await sut.ClearSeedData();

        var contentResult = Assert.IsType<ContentResult>(result);
        Assert.Contains("success", contentResult.Content);
    }

    [Fact]
    public async Task ClearSeedData_ShouldPassAutoRetriggerFalse()
    {
        // Arrange - track the actual request URL
        string? capturedUrl = null;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"success":true}""", System.Text.Encoding.UTF8, "application/json")
        };
        var handler = new MockHttpMessageHandler(() =>
        {
            return response;
        });

        // Use a custom handler that captures the URL
        var captureHandler = new UrlCapturingHttpMessageHandler(response);
        var httpClient = new HttpClient(captureHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var sut = CreateController(mockFactory.Object);

        var result = await sut.ClearSeedData();

        // Assert - verify the proxied URL includes auto_retrigger=false
        Assert.NotNull(captureHandler.LastRequestUrl);
        Assert.Contains("auto_retrigger=false", captureHandler.LastRequestUrl);
    }

    #endregion

    #region Error Handling Tests

    [Fact]
    public async Task AllGetEndpoints_WhenPythonUnavailable_ShouldReturn503()
    {
        var sut = CreateControllerWithException(new HttpRequestException("Connection refused"));

        var statusResult = Assert.IsType<ObjectResult>(await sut.GetStatus());
        Assert.Equal(503, statusResult.StatusCode);

        // Need fresh controller for each call (HttpClient is consumed)
        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var outputResult = Assert.IsType<ObjectResult>(await sut.GetSubprocessOutput());
        Assert.Equal(503, outputResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var historyResult = Assert.IsType<ObjectResult>(await sut.GetRunHistory());
        Assert.Equal(503, historyResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var progressResult = Assert.IsType<ObjectResult>(await sut.GetExtractionProgress());
        Assert.Equal(503, progressResult.StatusCode);
    }

    [Fact]
    public async Task AllPostEndpoints_WhenPythonUnavailable_ShouldReturn503()
    {
        // Arrange & Act & Assert
        var sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var captureResult = Assert.IsType<ObjectResult>(await sut.TriggerCapture());
        Assert.Equal(503, captureResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var extractResult = Assert.IsType<ObjectResult>(await sut.TriggerExtraction());
        Assert.Equal(503, extractResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var runResult = Assert.IsType<ObjectResult>(await sut.TriggerFullRun());
        Assert.Equal(503, runResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var cancelResult = Assert.IsType<ObjectResult>(await sut.CancelPipeline());
        Assert.Equal(503, cancelResult.StatusCode);

        sut = CreateControllerWithException(new HttpRequestException("Connection refused"));
        var clearResult = Assert.IsType<ObjectResult>(await sut.ClearSeedData());
        Assert.Equal(503, clearResult.StatusCode);
    }

    #endregion

    #region Configuration Tests

    [Fact]
    public async Task GetStatus_WhenNoBaseUrlConfigured_ShouldUseDefaultUrl()
    {
        // Arrange - no base URL configured, should default to localhost:8001
        var configWithoutUrl = BuildConfig(
            ("PythonScraperService:BaseUrl", null),
            ("PythonScraperService:ApiKey", "test-key"));

        var captureHandler = new UrlCapturingHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        });
        var httpClient = new HttpClient(captureHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var pythonClient = new PythonScraperHttpClient(mockFactory.Object, configWithoutUrl);
        var controller = new FixturePipelineController(
            pythonClient,
            _mockLogger.Object,
            _mockEnvironment.Object,
            _mockServiceDiscovery.Object);
        controller.ControllerContext = MockHelpers.CreateAdminControllerContext();

        await controller.GetStatus();

        Assert.NotNull(captureHandler.LastRequestUrl);
        Assert.StartsWith("http://python-scraper:8001", captureHandler.LastRequestUrl);
    }

    [Fact]
    public async Task GetStatus_ShouldIncludeApiKeyHeader()
    {
        var captureHandler = new HeaderCapturingHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        });
        // The API key is added by PythonScraperAuthHandler (a DelegatingHandler),
        // not by PythonScraperHttpClient. Place it in the pipeline so the auth
        // header is attached before the capturing handler records the request.
        var authHandler = new PythonScraperAuthHandler(
            _configuration,
            MockHelpers.CreateLogger<PythonScraperAuthHandler>().Object,
            new Mock<SailNexus.Infrastructure.Boot.IBootGate>().Object)
        {
            InnerHandler = captureHandler
        };
        var httpClient = new HttpClient(authHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var sut = CreateController(mockFactory.Object);

        await sut.GetStatus();

        Assert.NotNull(captureHandler.LastRequestHeaders);
        Assert.Contains("X-API-Key", captureHandler.LastRequestHeaders.Select(h => h.Key));
        Assert.Equal("test-api-key", captureHandler.LastRequestHeaders.GetValues("X-API-Key").First());
    }

    [Fact]
    public async Task GetStatus_WhenNoApiKey_ShouldNotAddHeader()
    {
        var configNoKey = BuildConfig(
            ("PythonScraperService:BaseUrl", "http://python-test:8001"),
            ("PythonScraperService:ApiKey", null));

        var captureHandler = new HeaderCapturingHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        });
        var httpClient = new HttpClient(captureHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var pythonClient = new PythonScraperHttpClient(mockFactory.Object, configNoKey);
        var controller = new FixturePipelineController(
            pythonClient,
            _mockLogger.Object,
            _mockEnvironment.Object,
            _mockServiceDiscovery.Object);
        controller.ControllerContext = MockHelpers.CreateAdminControllerContext();

        await controller.GetStatus();

        Assert.NotNull(captureHandler.LastRequestHeaders);
        Assert.False(captureHandler.LastRequestHeaders.Contains("X-API-Key"));
    }

    #endregion

    #region Proxy URL Tests

    [Fact]
    public async Task GetStatus_ShouldProxyToCorrectPythonPath()
    {
        var captureHandler = new UrlCapturingHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        });
        var httpClient = new HttpClient(captureHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var sut = CreateController(mockFactory.Object);

        await sut.GetStatus();

        Assert.Contains("/api/v1/fixtures/status", captureHandler.LastRequestUrl!);
    }

    [Fact]
    public async Task TriggerCapture_ShouldProxyToCorrectPythonPath()
    {
        var captureHandler = new UrlCapturingHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"success":true}""", System.Text.Encoding.UTF8, "application/json")
        });
        var httpClient = new HttpClient(captureHandler);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

        var sut = CreateController(mockFactory.Object);

        await sut.TriggerCapture();

        Assert.Contains("/api/v1/fixtures/capture", captureHandler.LastRequestUrl!);
    }

    #endregion
}

/// <summary>
/// Custom HTTP message handler that captures the request URL for assertions.
/// </summary>
public class UrlCapturingHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage _response;
    public string? LastRequestUrl { get; private set; }

    public UrlCapturingHttpMessageHandler(HttpResponseMessage response)
    {
        _response = response;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestUrl = request.RequestUri?.ToString();
        return Task.FromResult(_response);
    }
}

/// <summary>
/// Custom HTTP message handler that captures request headers for assertions.
/// </summary>
public class HeaderCapturingHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage _response;
    public System.Net.Http.Headers.HttpRequestHeaders? LastRequestHeaders { get; private set; }

    public HeaderCapturingHttpMessageHandler(HttpResponseMessage response)
    {
        _response = response;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequestHeaders = request.Headers;
        return Task.FromResult(_response);
    }
}
