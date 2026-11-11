using Moq;
using SailNexus.Infrastructure;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for RateLimitingMiddleware
/// </summary>
public class RateLimitingMiddlewareTests
{
    private readonly Mock<ILogger<RateLimitingMiddleware>> _mockLogger;
    private readonly IConfiguration _configuration;
    private readonly Mock<IRateLimitingService> _mockRateLimitingService;
    private readonly Mock<IStructuredLoggingService> _mockStructuredLogging;
    private readonly Mock<IHostEnvironment> _mockEnvironment;

    public RateLimitingMiddlewareTests()
    {
        _mockLogger = new Mock<ILogger<RateLimitingMiddleware>>();
        _mockRateLimitingService = new Mock<IRateLimitingService>();
        _mockStructuredLogging = new Mock<IStructuredLoggingService>();
        _mockEnvironment = new Mock<IHostEnvironment>();
        _mockEnvironment.Setup(e => e.EnvironmentName).Returns("Development");

        // Setup configuration using in-memory collection (cannot mock extension methods like Get<T>())
        var configurationData = new Dictionary<string, string?>
        {
            // No additional skip paths configured - middleware uses built-in defaults
        };
        _configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configurationData)
            .Build();

        // Setup default structured logging
        _mockStructuredLogging.Setup(s => s.GetCurrentCorrelationId()).Returns("test-correlation-id");
    }

    private RateLimitingMiddleware CreateMiddleware(RequestDelegate next)
    {
        return new RateLimitingMiddleware(next, _mockLogger.Object, _configuration, _mockEnvironment.Object);
    }

    [Fact]
    public async Task InvokeAsync_WhenAllowed_ShouldCallNext()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldReturn429()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupExceededRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.Equal(429, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldReturnJsonError()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupExceededRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.Equal("application/json", context.Response.ContentType);
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();
        Assert.Contains("Rate limit exceeded", responseBody);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldSetRateLimitHeaders()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupExceededRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.Contains("X-RateLimit-Limit", context.Response.Headers.Keys);
        Assert.Contains("X-RateLimit-Remaining", context.Response.Headers.Keys);
        Assert.Contains("X-RateLimit-Reset", context.Response.Headers.Keys);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldSetRetryAfterHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var exceededResult = new RateLimitResult
        {
            IsAllowed = false,
            Limit = 100,
            Remaining = 0,
            ResetTime = DateTime.UtcNow.AddMinutes(1),
            RetryAfter = TimeSpan.FromSeconds(60),
            RuleName = "ip_rate_limit",
            Reason = "Rate limit exceeded"
        };

        SetupRateLimitResults(exceededResult);

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.Contains("Retry-After", context.Response.Headers.Keys);
        Assert.Equal("60", context.Response.Headers["Retry-After"]);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/metrics")]
    [InlineData("/hangfire")]
    [InlineData("/scraperHub")]
    [InlineData("/notificationHub")]
    [InlineData("/priceUpdateHub")]
    [InlineData("/favicon.ico")]
    [InlineData("/_framework/blazor.js")]
    public async Task InvokeAsync_ShouldSkipRateLimitForExemptPaths(string path)
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext(path);

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        Assert.True(nextCalled);
        // Should not have called rate limiting service for exempt paths
        _mockRateLimitingService.Verify(
            s => s.CheckIpRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_ShouldCheckIpBasedRateLimit()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.168.10.1");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockRateLimitingService.Verify(
            s => s.CheckIpRateLimitAsync("192.168.10.1", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldCheckUserBasedRateLimitForAuthenticatedUsers()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateAuthenticatedHttpContext("/api/test", "user123");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockRateLimitingService.Verify(
            s => s.CheckUserRateLimitAsync("user123", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldCheckApiKeyBasedRateLimitWhenApiKeyProvided()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Key"] = "test-api-key";

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockRateLimitingService.Verify(
            s => s.CheckApiKeyRateLimitAsync("test-api-key", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldCheckGlobalRateLimit()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockRateLimitingService.Verify(
            s => s.CheckGlobalRateLimitAsync("/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseMostRestrictiveRateLimitForHeaders()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var ipResult = CreateAllowedResult("ip_rate_limit", 100, 80);
        var globalResult = CreateAllowedResult("global_rate_limit", 1000, 500);

        _mockRateLimitingService
            .Setup(s => s.CheckIpRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ipResult);
        _mockRateLimitingService
            .Setup(s => s.CheckGlobalRateLimitAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(globalResult);

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        // Assert - Should use IP rate limit (more restrictive with 80 remaining vs 500)
        Assert.Equal("80", context.Response.Headers["X-RateLimit-Remaining"]);
        Assert.Equal("100", context.Response.Headers["X-RateLimit-Limit"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldGetClientIpFromRemoteIpAddress()
    {
        // Arrange - ForwardedHeaders middleware processes X-Forwarded-For and sets RemoteIpAddress,
        // so we simulate that by setting RemoteIpAddress directly.
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        // Assert - Should use RemoteIpAddress (set by ForwardedHeaders middleware from X-Forwarded-For)
        _mockRateLimitingService.Verify(
            s => s.CheckIpRateLimitAsync("10.0.0.1", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldFallbackToUnknownWhenNoIpAddress()
    {
        // Arrange - No RemoteIpAddress set
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        // Assert - Falls back to "unknown"
        _mockRateLimitingService.Verify(
            s => s.CheckIpRateLimitAsync("unknown", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractApiKeyFromBearerToken()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Authorization"] = "Bearer test-bearer-token";

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        // Assert - Middleware extracts user ID from JWT claims; falls back to "bearer-user" when no sub claim
        _mockRateLimitingService.Verify(
            s => s.CheckApiKeyRateLimitAsync("bearer-user", "/api/test", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitingServiceThrows_ShouldFailOpen()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        _mockRateLimitingService
            .Setup(s => s.CheckIpRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Service unavailable"));

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        // Assert - Should fail open (continue to next middleware)
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_ShouldRecordSuccessfulRequests()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupAllowedRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockRateLimitingService.Verify(
            s => s.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task InvokeAsync_ShouldLogSecurityEventOnRateLimitExceeded()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        SetupExceededRateLimits();

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        _mockStructuredLogging.Verify(
            s => s.LogSecurityEvent(
                "RateLimitExceeded",
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                false,
                It.IsAny<string?>(),
                It.IsAny<string?>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_RateLimitResponseShouldContainAllRequiredFields()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var exceededResult = new RateLimitResult
        {
            IsAllowed = false,
            Limit = 100,
            Remaining = 0,
            ResetTime = DateTime.UtcNow.AddMinutes(1),
            RetryAfter = TimeSpan.FromSeconds(30),
            RuleName = "test_rule",
            Reason = "Rate limit exceeded for testing"
        };

        SetupRateLimitResults(exceededResult);

        var middleware = CreateMiddleware(next);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context, _mockRateLimitingService.Object, _mockStructuredLogging.Object);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();
        var response = JsonSerializer.Deserialize<JsonElement>(responseBody);

        Assert.True(response.TryGetProperty("error", out _), "429 response body must include 'error' field");
        Assert.True(response.TryGetProperty("message", out _), "429 response body must include 'message' field");
        Assert.True(response.TryGetProperty("rule", out _), "429 response body must include 'rule' field identifying the matched rule");
        Assert.True(response.TryGetProperty("limit", out _), "429 response body must include 'limit' field");
        Assert.True(response.TryGetProperty("remaining", out _), "429 response body must include 'remaining' field");
        Assert.True(response.TryGetProperty("retryAfter", out _), "429 response body must include 'retryAfter' field");
    }

    private void SetupAllowedRateLimits()
    {
        var allowedResult = CreateAllowedResult("default", 100, 99);

        _mockRateLimitingService
            .Setup(s => s.CheckIpRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(allowedResult);
        _mockRateLimitingService
            .Setup(s => s.CheckUserRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(allowedResult);
        _mockRateLimitingService
            .Setup(s => s.CheckApiKeyRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(allowedResult);
        _mockRateLimitingService
            .Setup(s => s.CheckGlobalRateLimitAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(allowedResult);
        _mockRateLimitingService
            .Setup(s => s.RecordRequestAsync(It.IsAny<string>(), It.IsAny<RateLimitRule>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupExceededRateLimits()
    {
        var exceededResult = new RateLimitResult
        {
            IsAllowed = false,
            Limit = 100,
            Remaining = 0,
            ResetTime = DateTime.UtcNow.AddMinutes(1),
            RetryAfter = TimeSpan.Zero,
            RuleName = "ip_rate_limit",
            Reason = "Rate limit exceeded"
        };

        SetupRateLimitResults(exceededResult);
    }

    private void SetupRateLimitResults(RateLimitResult result)
    {
        _mockRateLimitingService
            .Setup(s => s.CheckIpRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        _mockRateLimitingService
            .Setup(s => s.CheckUserRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        _mockRateLimitingService
            .Setup(s => s.CheckApiKeyRateLimitAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
        _mockRateLimitingService
            .Setup(s => s.CheckGlobalRateLimitAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);
    }

    private static RateLimitResult CreateAllowedResult(string ruleName, int limit, int remaining)
    {
        return new RateLimitResult
        {
            IsAllowed = true,
            Limit = limit,
            Remaining = remaining,
            ResetTime = DateTime.UtcNow.AddMinutes(1),
            RetryAfter = TimeSpan.Zero,
            RuleName = ruleName,
            Action = RateLimitAction.Log
        };
    }

    private static DefaultHttpContext CreateHttpContext(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = "GET";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static DefaultHttpContext CreateAuthenticatedHttpContext(string path, string userName)
    {
        var context = CreateHttpContext(path);
        var claims = new System.Security.Claims.Claim[]
        {
            new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, userName)
        };
        var identity = new System.Security.Claims.ClaimsIdentity(claims, "Test");
        context.User = new System.Security.Claims.ClaimsPrincipal(identity);
        return context;
    }
}
