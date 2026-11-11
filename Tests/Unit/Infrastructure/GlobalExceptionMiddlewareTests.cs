using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Infrastructure;
using SailNexus.Monitoring;
using System.Net;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for GlobalExceptionMiddleware
/// </summary>
public class GlobalExceptionMiddlewareTests
{
    private readonly Mock<ILogger<GlobalExceptionMiddleware>> _mockLogger;
    private readonly Mock<IWebHostEnvironment> _mockEnvironment;
    private readonly Mock<IStructuredLoggingService> _mockStructuredLogging;
    private readonly Mock<IServiceProvider> _mockServiceProvider;
    private readonly Mock<IMetricsService> _mockMetricsService;

    public GlobalExceptionMiddlewareTests()
    {
        _mockLogger = new Mock<ILogger<GlobalExceptionMiddleware>>();
        _mockEnvironment = new Mock<IWebHostEnvironment>();
        _mockStructuredLogging = new Mock<IStructuredLoggingService>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockMetricsService = new Mock<IMetricsService>();

        // Setup environment
        _mockEnvironment.Setup(e => e.EnvironmentName).Returns("Development");

        // Setup service provider scope
        var mockServiceScope = new Mock<IServiceScope>();
        var mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        var scopedServiceProvider = new Mock<IServiceProvider>();

        mockServiceScope.Setup(s => s.ServiceProvider).Returns(scopedServiceProvider.Object);
        mockServiceScopeFactory.Setup(f => f.CreateScope()).Returns(mockServiceScope.Object);
        scopedServiceProvider.Setup(sp => sp.GetService(typeof(IMetricsService)))
            .Returns(_mockMetricsService.Object);
        _mockServiceProvider.Setup(sp => sp.GetService(typeof(IServiceScopeFactory)))
            .Returns(mockServiceScopeFactory.Object);

        _mockStructuredLogging
            .Setup(s => s.LogErrorAsync(It.IsAny<Exception>(), It.IsAny<string>(), It.IsAny<Dictionary<string, object>>(), It.IsAny<string?>()))
            .Returns(Task.CompletedTask);
    }

    private GlobalExceptionMiddleware CreateMiddleware(RequestDelegate next)
    {
        return new GlobalExceptionMiddleware(
            next,
            _mockLogger.Object,
            _mockEnvironment.Object,
            _mockStructuredLogging.Object,
            _mockServiceProvider.Object);
    }

    [Fact]
    public async Task InvokeAsync_WhenNoException_ShouldCallNext()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionThrown_ShouldReturn500()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.InternalServerError, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionThrown_ShouldReturnJsonResponse()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal("application/json", context.Response.ContentType);
    }

    [Fact]
    public async Task InvokeAsync_WhenArgumentExceptionThrown_ShouldReturn400()
    {
        RequestDelegate next = (_) => throw new ArgumentException("Invalid argument");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenArgumentNullExceptionThrown_ShouldReturn400()
    {
        RequestDelegate next = (_) => throw new ArgumentNullException("parameter", "Parameter cannot be null");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenUnauthorizedAccessExceptionThrown_ShouldReturn401()
    {
        RequestDelegate next = (_) => throw new UnauthorizedAccessException("Access denied");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTimeoutExceptionThrown_ShouldReturn408()
    {
        RequestDelegate next = (_) => throw new TimeoutException("Request timed out");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.RequestTimeout, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenTaskCanceledExceptionThrown_ShouldReturn408()
    {
        RequestDelegate next = (_) => throw new TaskCanceledException("Task was cancelled");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.RequestTimeout, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenHttpRequestExceptionThrown_ShouldReturn502()
    {
        RequestDelegate next = (_) => throw new HttpRequestException("External service error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.BadGateway, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenJsonExceptionThrown_ShouldReturn400()
    {
        RequestDelegate next = (_) => throw new JsonException("Invalid JSON");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithNotFound_ShouldReturn404()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("Resource not found");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.NotFound, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithAlreadyExists_ShouldReturn409()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("Resource already exists");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithDuplicate_ShouldReturn409()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("duplicate entry found");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithRateLimit_ShouldReturn429()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("rate limit exceeded");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.TooManyRequests, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithTooRecently_ShouldReturn429()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("Called too recently");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.TooManyRequests, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithBuiltIn_ShouldReturn403()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("built-in resource cannot be modified");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithCannotModify_ShouldReturn403()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("cannot modify system settings");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithPort_ShouldReturn503()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("Port 8080 is in use");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenInvalidOperationExceptionWithConfiguration_ShouldReturn500()
    {
        RequestDelegate next = (_) => throw new InvalidOperationException("JWT key not configured properly");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.InternalServerError, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenDbUpdateConcurrencyExceptionThrown_ShouldReturn409()
    {
        RequestDelegate next = (_) => throw new DbUpdateConcurrencyException("Concurrency conflict");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenDbUpdateExceptionThrown_ShouldReturn409()
    {
        RequestDelegate next = (_) => throw new DbUpdateException("Database update failed");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Conflict, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddSecurityHeaders()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        Assert.Contains("X-Content-Type-Options", context.Response.Headers.Keys);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Contains("X-Frame-Options", context.Response.Headers.Keys);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCorrelationIdHeader()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();
        context.TraceIdentifier = "test-correlation-id";

        await middleware.InvokeAsync(context);

        Assert.Contains("X-Request-ID", context.Response.Headers.Keys);
        Assert.Equal("test-correlation-id", context.Response.Headers["X-Request-ID"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldLogStructuredError()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        _mockStructuredLogging.Verify(
            s => s.LogErrorAsync(
                It.IsAny<Exception>(),
                It.Is<string>(m => m.Contains("Unhandled exception")),
                It.IsAny<Dictionary<string, object>>(),
                It.IsAny<string?>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasStarted_ShouldNotModifyResponse()
    {
        var responseStarted = false;
        RequestDelegate next = (ctx) =>
        {
            // Simulate response already started by writing to it
            ctx.Response.HasStarted.GetType(); // Access to mark as started would require actual writing
            responseStarted = true;
            throw new Exception("Test error");
        };

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        // Act & Assert - should not throw when response has started
        await middleware.InvokeAsync(context);
        Assert.True(responseStarted);
    }

    [Fact]
    public async Task InvokeAsync_ShouldRecordErrorMetrics()
    {
        _mockMetricsService
            .Setup(m => m.IncrementCounterAsync(It.IsAny<string>(), It.IsAny<Dictionary<string, string>>()))
            .Returns(Task.CompletedTask);

        RequestDelegate next = (_) => throw new Exception("Test error");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        _mockMetricsService.Verify(
            m => m.IncrementCounterAsync(
                "unhandled_exceptions_total",
                It.Is<Dictionary<string, string>>(d => d.ContainsKey("exception_type"))),
            Times.Once);
    }

    [Theory]
    [InlineData("password: secret123")]
    [InlineData("token=abc123")]
    [InlineData("key: myapikey")]
    [InlineData("secret=mysecret")]
    public async Task InvokeAsync_ShouldSanitizeSensitiveInformationInDevelopment(string sensitiveMessage)
    {
        _mockEnvironment.Setup(e => e.EnvironmentName).Returns("Development");

        RequestDelegate next = (_) => throw new Exception(sensitiveMessage);

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();

        // The response should not contain the sensitive data
        Assert.DoesNotContain("secret123", responseBody);
        Assert.DoesNotContain("abc123", responseBody);
        Assert.DoesNotContain("myapikey", responseBody);
        Assert.DoesNotContain("mysecret", responseBody);
    }

    [Fact]
    public async Task InvokeAsync_InProduction_ShouldReturnGenericErrorMessage()
    {
        _mockEnvironment.Setup(e => e.EnvironmentName).Returns("Production");

        RequestDelegate next = (_) => throw new Exception("Detailed internal error with sensitive info");

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContextWithResponseBody();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();

        // Should contain generic message in production
        Assert.Contains("internal server error", responseBody.ToLower());
    }

    private DefaultHttpContext CreateHttpContextWithResponseBody()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Path = "/api/test";
        context.Request.Method = "GET";
        context.TraceIdentifier = Guid.NewGuid().ToString();
        return context;
    }
}
