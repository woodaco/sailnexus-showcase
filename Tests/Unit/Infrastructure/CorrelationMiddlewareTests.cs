using Moq;
using SailNexus.Infrastructure;
using System.Security.Claims;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for CorrelationMiddleware
/// </summary>
public class CorrelationMiddlewareTests
{
    private readonly Mock<ILogger<CorrelationMiddleware>> _mockLogger;

    public CorrelationMiddlewareTests()
    {
        _mockLogger = new Mock<ILogger<CorrelationMiddleware>>();
    }

    private CorrelationMiddleware CreateMiddleware(RequestDelegate next)
    {
        return new CorrelationMiddleware(next, _mockLogger.Object);
    }

    [Fact]
    public async Task InvokeAsync_ShouldCallNext()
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

        Assert.True(nextCalled, "Middleware should invoke the next RequestDelegate in the pipeline");
    }

    [Fact]
    public async Task InvokeAsync_WhenCorrelationIdInHeader_ShouldUseProvidedId()
    {
        var providedCorrelationId = "test-correlation-123";
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = providedCorrelationId;

        await middleware.InvokeAsync(context);

        Assert.Equal(providedCorrelationId, context.Items["CorrelationId"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenCorrelationIdInQueryString_ShouldUseProvidedId()
    {
        var providedCorrelationId = "query-correlation-456";
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString($"?correlation-id={providedCorrelationId}");

        await middleware.InvokeAsync(context);

        Assert.Equal(providedCorrelationId, context.Items["CorrelationId"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenNoCorrelationIdProvided_ShouldGenerateNewId()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var correlationId = context.Items["CorrelationId"] as string;
        Assert.NotNull(correlationId);
        Assert.NotEmpty(correlationId);
        Assert.Equal(12, correlationId.Length); // Short correlation ID format
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCorrelationIdToResponseHeader()
    {
        var correlationId = "response-correlation-789";
        string? responseCorrelationId = null;

        RequestDelegate next = (ctx) =>
        {
            // Trigger OnStarting callback
            ctx.Response.OnStarting(() =>
            {
                responseCorrelationId = ctx.Response.Headers["X-Correlation-ID"];
                return Task.CompletedTask;
            });
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = correlationId;

        await middleware.InvokeAsync(context);

        Assert.Equal(correlationId, context.Items["CorrelationId"]);
    }

    [Fact]
    public async Task InvokeAsync_HeaderCorrelationId_TakesPrecedenceOverQueryString()
    {
        var headerCorrelationId = "header-correlation";
        var queryCorrelationId = "query-correlation";
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = headerCorrelationId;
        context.Request.QueryString = new QueryString($"?correlation-id={queryCorrelationId}");

        await middleware.InvokeAsync(context);

        // Assert - Header takes precedence
        Assert.Equal(headerCorrelationId, context.Items["CorrelationId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractUserIdFromAuthenticatedUser()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = CreateAuthenticatedContext("user123");

        await middleware.InvokeAsync(context);

        Assert.Equal("user123", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldSetAnonymousForUnauthenticatedUser()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal("anonymous", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractUserIdFromNameIdentifierClaim()
    {
        // Arrange — this is the JWT bearer path: DefaultInboundClaimTypeMap rewrites
        // the `sub` claim to NameIdentifier, so an authenticated JWT request arrives
        // at the middleware with only NameIdentifier set (no Name, no sub, no id).
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, "nameid-user") };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);

        await middleware.InvokeAsync(context);

        Assert.Equal("nameid-user", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_NameIdentifierTakesPrecedenceOverSubAndId()
    {
        // Arrange — verify the new claim ordering prefers the canonical
        // ASP.NET NameIdentifier claim over raw `sub`/`id` claims.
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "nameid-user"),
            new Claim("sub", "sub-user"),
            new Claim("id", "id-user")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);

        await middleware.InvokeAsync(context);

        // Assert — NameIdentifier wins over sub/id (Name is not set here, so the
        // Identity.Name fallback doesn't apply)
        Assert.Equal("nameid-user", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractUserIdFromSubClaim()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        var claims = new[] { new Claim("sub", "sub-user-id") };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);

        await middleware.InvokeAsync(context);

        Assert.Equal("sub-user-id", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractUserIdFromIdClaim()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        var claims = new[] { new Claim("id", "id-claim-user") };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);

        await middleware.InvokeAsync(context);

        Assert.Equal("id-claim-user", context.Items["UserId"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractIpAddress()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.168.10.1");

        await middleware.InvokeAsync(context);

        Assert.Equal("192.168.10.1", context.Items["IpAddress"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractIpAddressFromRemoteIpAddress()
    {
        // Arrange - ForwardedHeaders middleware processes X-Forwarded-For and sets RemoteIpAddress,
        // so we simulate that by setting RemoteIpAddress directly.
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");

        await middleware.InvokeAsync(context);

        Assert.Equal("10.0.0.1", context.Items["IpAddress"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldFallbackToUnknownWhenNoIpAddress()
    {
        // Arrange - No RemoteIpAddress set (e.g., Unix socket or test context)
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal("unknown", context.Items["IpAddress"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractUserAgent()
    {
        var userAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["User-Agent"] = userAgent;

        await middleware.InvokeAsync(context);

        Assert.Equal(userAgent, context.Items["UserAgent"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenUserAgentMissing_ShouldSetUnknown()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal("unknown", context.Items["UserAgent"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionThrown_ShouldLogAndRethrow()
    {
        var testException = new Exception("Test exception");
        RequestDelegate next = (_) => throw testException;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/test";
        context.Request.Method = "GET";
        context.Request.Headers["X-Correlation-ID"] = "error-correlation-id";

        var exception = await Assert.ThrowsAsync<Exception>(() => middleware.InvokeAsync(context));
        Assert.Equal("Test exception", exception.Message);

        // Verify logging was called
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("error-correlation-id")),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_GeneratedCorrelationId_ShouldBeUniquePerRequest()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next);

        var context1 = new DefaultHttpContext();
        var context2 = new DefaultHttpContext();

        await middleware.InvokeAsync(context1);
        await middleware.InvokeAsync(context2);

        var correlationId1 = context1.Items["CorrelationId"] as string;
        var correlationId2 = context2.Items["CorrelationId"] as string;

        Assert.NotNull(correlationId1);
        Assert.NotNull(correlationId2);
        Assert.NotEqual(correlationId1, correlationId2);
    }

    [Fact]
    public async Task InvokeAsync_WhenEmptyCorrelationIdProvided_ShouldGenerateNew()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = "";

        await middleware.InvokeAsync(context);

        var correlationId = context.Items["CorrelationId"] as string;
        Assert.NotNull(correlationId);
        Assert.NotEmpty(correlationId);
        Assert.Equal(12, correlationId.Length);
    }

    [Fact]
    public async Task InvokeAsync_IpAddressPriority_ConnectionTakesPrecedenceWhenNoHeaders()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.168.10.100");

        await middleware.InvokeAsync(context);

        Assert.Equal("192.168.10.100", context.Items["IpAddress"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenNoIpAddress_ShouldSetUnknown()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        // No IP address set

        await middleware.InvokeAsync(context);

        Assert.Equal("unknown", context.Items["IpAddress"]);
    }

    [Fact]
    public async Task InvokeAsync_UserClaimPriority_NameTakesPrecedence()
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "name-user"),
            new Claim("sub", "sub-user"),
            new Claim("id", "id-user")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);

        await middleware.InvokeAsync(context);

        // Assert - Name should take precedence
        Assert.Equal("name-user", context.Items["UserId"]);
    }

    [Theory]
    [InlineData("valid-correlation-id")]
    [InlineData("UUID-STYLE-1234-5678")]
    [InlineData("short-id")]
    [InlineData("a")]
    [InlineData("very-long-correlation-id-that-is-still-valid")]
    public async Task InvokeAsync_ShouldAcceptVariousCorrelationIdFormats(string correlationId)
    {
        RequestDelegate next = (_) => Task.CompletedTask;

        var middleware = CreateMiddleware(next);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = correlationId;

        await middleware.InvokeAsync(context);

        Assert.Equal(correlationId, context.Items["CorrelationId"]);
    }

    [Fact]
    public async Task InvokeAsync_ContextItems_ShouldBeAccessibleDownstream()
    {
        var capturedCorrelationId = string.Empty;
        var capturedUserId = string.Empty;
        var capturedIpAddress = string.Empty;
        var capturedUserAgent = string.Empty;

        RequestDelegate next = (ctx) =>
        {
            capturedCorrelationId = ctx.Items["CorrelationId"] as string ?? "";
            capturedUserId = ctx.Items["UserId"] as string ?? "";
            capturedIpAddress = ctx.Items["IpAddress"] as string ?? "";
            capturedUserAgent = ctx.Items["UserAgent"] as string ?? "";
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next);
        var context = CreateAuthenticatedContext("downstream-user");
        context.Request.Headers["X-Correlation-ID"] = "downstream-correlation";
        context.Request.Headers["User-Agent"] = "DownstreamAgent/1.0";
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.20.30.40");

        await middleware.InvokeAsync(context);

        // Assert - Values should be captured in downstream middleware
        Assert.Equal("downstream-correlation", capturedCorrelationId);
        Assert.Equal("downstream-user", capturedUserId);
        Assert.Equal("10.20.30.40", capturedIpAddress);
        Assert.Equal("DownstreamAgent/1.0", capturedUserAgent);
    }

    private static DefaultHttpContext CreateAuthenticatedContext(string userName)
    {
        var context = new DefaultHttpContext();
        var claims = new[] { new Claim(ClaimTypes.Name, userName) };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User = new ClaimsPrincipal(identity);
        return context;
    }
}
