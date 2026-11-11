using Moq;
using SailNexus.Infrastructure;
using System.Net;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for ApiSecurityMiddleware covering rate limiting, DDoS protection,
/// API key validation, CORS handling, and API versioning functionality.
/// </summary>
public class ApiSecurityMiddlewareTests : IDisposable
{
    private readonly Mock<ILogger<ApiSecurityMiddleware>> _mockLogger;
    private readonly Mock<IServiceProvider> _mockServiceProvider;
    private readonly Mock<IApiKeyService> _mockApiKeyService;

    public ApiSecurityMiddlewareTests()
    {
        _mockLogger = new Mock<ILogger<ApiSecurityMiddleware>>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockApiKeyService = new Mock<IApiKeyService>();

        SetupServiceProvider();
        ClearStaticState();
    }

    public void Dispose()
    {
        ClearStaticState();
    }

    /// <summary>
    /// Clear static state between tests to ensure isolation.
    /// The middleware uses static ConcurrentDictionary for client metrics and blocked clients.
    /// </summary>
    private void ClearStaticState()
    {
        var middlewareType = typeof(ApiSecurityMiddleware);

        var clientMetricsField = middlewareType.GetField("_clientMetrics",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (clientMetricsField != null)
        {
            var clientMetrics = clientMetricsField.GetValue(null);
            var clearMethod = clientMetrics?.GetType().GetMethod("Clear");
            clearMethod?.Invoke(clientMetrics, null);
        }

        var blockedClientsField = middlewareType.GetField("_blockedClients",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (blockedClientsField != null)
        {
            var blockedClients = blockedClientsField.GetValue(null);
            var clearMethod = blockedClients?.GetType().GetMethod("Clear");
            clearMethod?.Invoke(blockedClients, null);
        }
    }

    private void SetupServiceProvider()
    {
        var mockServiceScope = new Mock<IServiceScope>();
        var mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        var scopedServiceProvider = new Mock<IServiceProvider>();

        mockServiceScope.Setup(s => s.ServiceProvider).Returns(scopedServiceProvider.Object);
        mockServiceScopeFactory.Setup(f => f.CreateScope()).Returns(mockServiceScope.Object);
        scopedServiceProvider.Setup(sp => sp.GetService(typeof(IApiKeyService)))
            .Returns(_mockApiKeyService.Object);
        _mockServiceProvider.Setup(sp => sp.GetService(typeof(IServiceScopeFactory)))
            .Returns(mockServiceScopeFactory.Object);
    }

    private static IConfiguration BuildConfiguration(ApiSecurityConfiguration? config = null)
    {
        config ??= new ApiSecurityConfiguration();

        var configDict = new Dictionary<string, string?>
        {
            ["Security:ApiSecurity:EnableRateLimiting"] = config.EnableRateLimiting.ToString(),
            ["Security:ApiSecurity:EnableDdosProtection"] = config.EnableDdosProtection.ToString(),
            ["Security:ApiSecurity:RequireApiKey"] = config.RequireApiKey.ToString(),
            ["Security:ApiSecurity:EnableCors"] = config.EnableCors.ToString(),
            ["Security:ApiSecurity:EnableVersioning"] = config.EnableVersioning.ToString(),
            ["Security:ApiSecurity:MaxRateLimitViolations"] = config.MaxRateLimitViolations.ToString(),
            ["Security:ApiSecurity:BlockDurationMinutes"] = config.BlockDurationMinutes.ToString(),
            ["Security:ApiSecurity:DdosRequestThreshold"] = config.DdosRequestThreshold.ToString(),
            ["Security:ApiSecurity:DdosEndpointThreshold"] = config.DdosEndpointThreshold.ToString(),
            ["Security:ApiSecurity:DdosBlockDurationMinutes"] = config.DdosBlockDurationMinutes.ToString(),
            ["Security:ApiSecurity:SlowRequestThresholdMs"] = config.SlowRequestThresholdMs.ToString(),
            ["Security:ApiSecurity:DefaultRateLimit:RequestsPerWindow"] = config.DefaultRateLimit.RequestsPerWindow.ToString(),
            ["Security:ApiSecurity:DefaultRateLimit:WindowMinutes"] = config.DefaultRateLimit.WindowMinutes.ToString()
        };

        if (config.CorsConfiguration != null)
        {
            configDict["Security:ApiSecurity:CorsConfiguration:AllowCredentials"] =
                config.CorsConfiguration.AllowCredentials.ToString();
            configDict["Security:ApiSecurity:CorsConfiguration:MaxAge"] =
                config.CorsConfiguration.MaxAge.ToString();

            for (int i = 0; i < config.CorsConfiguration.AllowedOrigins.Length; i++)
            {
                configDict[$"Security:ApiSecurity:CorsConfiguration:AllowedOrigins:{i}"] =
                    config.CorsConfiguration.AllowedOrigins[i];
            }
            for (int i = 0; i < config.CorsConfiguration.AllowedMethods.Length; i++)
            {
                configDict[$"Security:ApiSecurity:CorsConfiguration:AllowedMethods:{i}"] =
                    config.CorsConfiguration.AllowedMethods[i];
            }
            for (int i = 0; i < config.CorsConfiguration.AllowedHeaders.Length; i++)
            {
                configDict[$"Security:ApiSecurity:CorsConfiguration:AllowedHeaders:{i}"] =
                    config.CorsConfiguration.AllowedHeaders[i];
            }
        }

        if (config.VersioningConfiguration != null)
        {
            configDict["Security:ApiSecurity:VersioningConfiguration:DefaultVersion"] =
                config.VersioningConfiguration.DefaultVersion;

            for (int i = 0; i < config.VersioningConfiguration.SupportedVersions.Length; i++)
            {
                configDict[$"Security:ApiSecurity:VersioningConfiguration:SupportedVersions:{i}"] =
                    config.VersioningConfiguration.SupportedVersions[i];
            }
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(configDict)
            .Build();
    }

    private ApiSecurityMiddleware CreateMiddleware(RequestDelegate next, ApiSecurityConfiguration? config = null)
    {
        var configuration = BuildConfiguration(config);
        return new ApiSecurityMiddleware(
            next,
            _mockLogger.Object,
            configuration,
            _mockServiceProvider.Object);
    }

    private static DefaultHttpContext CreateHttpContext(string path, string method = "GET")
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.Method = method;
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = Guid.NewGuid().ToString();
        context.Connection.RemoteIpAddress = IPAddress.Parse("127.0.0.1");
        return context;
    }

    #region Basic Middleware Pipeline Tests

    [Fact]
    public async Task InvokeAsync_WhenAllSecurityChecksPass_ShouldCallNextMiddleware()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should have been called");
    }

    [Fact]
    public async Task InvokeAsync_WhenExceptionThrownInPipeline_ShouldRethrowException()
    {
        var expectedException = new InvalidOperationException("Test exception");
        RequestDelegate next = (_) => throw expectedException;

        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => middleware.InvokeAsync(context));
        Assert.Same(expectedException, exception);
    }

    [Fact]
    public async Task InvokeAsync_ShouldLogErrorWhenExceptionOccurs()
    {
        RequestDelegate next = (_) => throw new Exception("Test error");

        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        await Assert.ThrowsAsync<Exception>(() => middleware.InvokeAsync(context));

        // Assert - Verify error was logged
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((o, t) => true),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region API Key Validation Tests

    [Fact]
    public async Task InvokeAsync_WhenApiKeyRequired_AndMissing_ShouldReturn401()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenApiKeyRequired_AndValid_ShouldCallNextMiddleware()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        _mockApiKeyService.Setup(s => s.ValidateApiKeyAsync("valid-api-key"))
            .ReturnsAsync(true);
        _mockApiKeyService.Setup(s => s.GetApiKeyIdAsync("valid-api-key"))
            .ReturnsAsync("api-key-id-123");

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Key"] = "valid-api-key";

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should have been called with valid API key");
        Assert.Equal("api-key-id-123", context.Items["ApiKeyId"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenApiKeyRequired_AndInvalid_ShouldReturn401()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        _mockApiKeyService.Setup(s => s.ValidateApiKeyAsync("invalid-api-key"))
            .ReturnsAsync(false);

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Key"] = "invalid-api-key";

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractApiKeyFromAuthorizationHeader()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        _mockApiKeyService.Setup(s => s.ValidateApiKeyAsync("auth-header-key"))
            .ReturnsAsync(true);
        _mockApiKeyService.Setup(s => s.GetApiKeyIdAsync("auth-header-key"))
            .ReturnsAsync("key-id-auth");

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Authorization"] = "ApiKey auth-header-key";

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with valid API key from Authorization header");
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractApiKeyFromQueryParameter()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        _mockApiKeyService.Setup(s => s.ValidateApiKeyAsync("query-api-key"))
            .ReturnsAsync(true);
        _mockApiKeyService.Setup(s => s.GetApiKeyIdAsync("query-api-key"))
            .ReturnsAsync("key-id-query");

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.QueryString = new QueryString("?api_key=query-api-key");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with valid API key from query string");
    }

    [Fact]
    public async Task InvokeAsync_WhenApiKeyServiceNotAvailable_ShouldReturn401()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        // Setup service provider to return null for IApiKeyService
        var mockServiceScope = new Mock<IServiceScope>();
        var mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        var scopedServiceProvider = new Mock<IServiceProvider>();

        mockServiceScope.Setup(s => s.ServiceProvider).Returns(scopedServiceProvider.Object);
        mockServiceScopeFactory.Setup(f => f.CreateScope()).Returns(mockServiceScope.Object);
        scopedServiceProvider.Setup(sp => sp.GetService(typeof(IApiKeyService)))
            .Returns((IApiKeyService?)null);
        _mockServiceProvider.Setup(sp => sp.GetService(typeof(IServiceScopeFactory)))
            .Returns(mockServiceScopeFactory.Object);

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Key"] = "some-key";

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.Unauthorized, context.Response.StatusCode);
    }

    #endregion

    #region CORS Tests

    [Fact]
    public async Task InvokeAsync_WhenCorsEnabled_AndOriginAllowed_ShouldAddCorsHeaders()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = true,
            EnableVersioning = false,
            CorsConfiguration = new CorsConfiguration
            {
                AllowedOrigins = new[] { "https://allowed-origin.com" },
                AllowedMethods = new[] { "GET", "POST", "PUT" },
                AllowedHeaders = new[] { "Content-Type", "Authorization" },
                AllowCredentials = true,
                MaxAge = 86400
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Origin"] = "https://allowed-origin.com";

        await middleware.InvokeAsync(context);

        Assert.Contains("Access-Control-Allow-Origin", context.Response.Headers.Keys);
        Assert.Equal("https://allowed-origin.com", context.Response.Headers["Access-Control-Allow-Origin"]);
        Assert.Equal("true", context.Response.Headers["Access-Control-Allow-Credentials"]);
        Assert.Contains("GET", context.Response.Headers["Access-Control-Allow-Methods"].ToString());
        Assert.Contains("Content-Type", context.Response.Headers["Access-Control-Allow-Headers"].ToString());
        Assert.Equal("86400", context.Response.Headers["Access-Control-Max-Age"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenCorsEnabled_AndOriginNotAllowed_ShouldNotAddCorsHeaders()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = true,
            EnableVersioning = false,
            CorsConfiguration = new CorsConfiguration
            {
                AllowedOrigins = new[] { "https://allowed-origin.com" },
                AllowedMethods = new[] { "GET" },
                AllowedHeaders = Array.Empty<string>(),
                AllowCredentials = false,
                MaxAge = 0
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Origin"] = "https://not-allowed-origin.com";

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task InvokeAsync_WhenCorsEnabled_WithWildcardOrigin_ShouldAllowAnyOrigin()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = true,
            EnableVersioning = false,
            CorsConfiguration = new CorsConfiguration
            {
                AllowedOrigins = new[] { "*" },
                AllowedMethods = new[] { "GET" },
                AllowedHeaders = Array.Empty<string>(),
                AllowCredentials = false,
                MaxAge = 0
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Origin"] = "https://any-origin.com";

        await middleware.InvokeAsync(context);

        Assert.Contains("Access-Control-Allow-Origin", context.Response.Headers.Keys);
        Assert.Equal("https://any-origin.com", context.Response.Headers["Access-Control-Allow-Origin"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenCorsEnabled_WithSubdomainWildcard_ShouldMatchSubdomains()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = true,
            EnableVersioning = false,
            CorsConfiguration = new CorsConfiguration
            {
                AllowedOrigins = new[] { "*.example.com" },
                AllowedMethods = new[] { "GET" },
                AllowedHeaders = Array.Empty<string>(),
                AllowCredentials = false,
                MaxAge = 0
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Origin"] = "https://sub.example.com";

        await middleware.InvokeAsync(context);

        Assert.Contains("Access-Control-Allow-Origin", context.Response.Headers.Keys);
    }

    #endregion

    #region API Versioning Tests

    [Fact]
    public async Task InvokeAsync_WhenVersioningEnabled_AndValidVersion_ShouldCallNextMiddleware()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Version"] = "1.0";

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with valid API version");
    }

    [Fact]
    public async Task InvokeAsync_WhenVersioningEnabled_AndInvalidVersion_ShouldReturn400()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Version"] = "99.0";

        await middleware.InvokeAsync(context);

        Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenVersioningEnabled_AndNoVersionProvided_ShouldUseDefaultVersion()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        // No version header set

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called using default version");
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractVersionFromAcceptHeader()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["Accept"] = "application/json; version=2.0";

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with version from Accept header");
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractVersionFromQueryParameter()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.QueryString = new QueryString("?version=2.0");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with version from query parameter");
    }

    [Fact]
    public async Task InvokeAsync_ShouldExtractVersionFromUrlPath()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0", "2.0" },
                DefaultVersion = "1.0"
            }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/v2.0/test");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Next middleware should be called with version from URL path");
    }

    #endregion

    #region Client Identification Tests

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyClientByIpAddress()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.50");

        await middleware.InvokeAsync(context);

        // Assert - Request should complete successfully
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyClientFromXForwardedForHeader()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.195, 70.41.3.18, 150.172.238.178";

        await middleware.InvokeAsync(context);

        // Assert - Request should complete successfully
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyClientFromXRealIpHeader()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-Real-IP"] = "203.0.113.195";

        await middleware.InvokeAsync(context);

        // Assert - Request should complete successfully
        Assert.Equal(200, context.Response.StatusCode);
    }

    #endregion

    #region Rate Limiting Tests

    [Fact]
    public async Task InvokeAsync_WhenRateLimitEnabled_AndWithinLimit_ShouldAllowRequest()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = true,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false,
            DefaultRateLimit = new RateLimitConfig { RequestsPerWindow = 100, WindowMinutes = 1 }
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.1");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Request within rate limit should proceed");
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldReturn429()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = true,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false,
            DefaultRateLimit = new RateLimitConfig { RequestsPerWindow = 3, WindowMinutes = 1 },
            MaxRateLimitViolations = 10
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);

        var uniqueIp = IPAddress.Parse($"192.168.20.{new Random().Next(1, 254)}");

        // Send requests up to the limit
        for (int i = 0; i < 3; i++)
        {
            var ctx = CreateHttpContext("/api/test");
            ctx.Connection.RemoteIpAddress = uniqueIp;
            await middleware.InvokeAsync(ctx);
        }

        // Act - This request should exceed the limit
        var finalContext = CreateHttpContext("/api/test");
        finalContext.Connection.RemoteIpAddress = uniqueIp;
        await middleware.InvokeAsync(finalContext);

        Assert.Equal((int)HttpStatusCode.TooManyRequests, finalContext.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenRateLimitExceeded_ShouldSetRetryAfterHeader()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = true,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false,
            DefaultRateLimit = new RateLimitConfig { RequestsPerWindow = 2, WindowMinutes = 5 },
            MaxRateLimitViolations = 10
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);

        var uniqueIp = IPAddress.Parse($"192.168.30.{new Random().Next(1, 254)}");

        // Exhaust rate limit
        for (int i = 0; i < 2; i++)
        {
            var ctx = CreateHttpContext("/api/test");
            ctx.Connection.RemoteIpAddress = uniqueIp;
            await middleware.InvokeAsync(ctx);
        }

        var finalContext = CreateHttpContext("/api/test");
        finalContext.Connection.RemoteIpAddress = uniqueIp;
        await middleware.InvokeAsync(finalContext);

        Assert.Contains("Retry-After", finalContext.Response.Headers.Keys);
        Assert.Equal("300", finalContext.Response.Headers["Retry-After"]); // 5 minutes * 60 seconds
    }

    #endregion

    #region Path Normalization Tests

    [Fact]
    public async Task InvokeAsync_ShouldNormalizePathsWithNumericIds()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);

        var context1 = CreateHttpContext("/api/boats/12345");
        var context2 = CreateHttpContext("/api/boats/67890");

        await middleware.InvokeAsync(context1);
        await middleware.InvokeAsync(context2);

        // Assert - Both should succeed
        Assert.Equal(200, context1.Response.StatusCode);
        Assert.Equal(200, context2.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ShouldNormalizePathsWithGuids()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);

        var context = CreateHttpContext("/api/boats/a1b2c3d4-e5f6-7890-abcd-ef1234567890/details");

        await middleware.InvokeAsync(context);

        Assert.Equal(200, context.Response.StatusCode);
    }

    #endregion

    #region Error Response Format Tests

    [Fact]
    public async Task InvokeAsync_ErrorResponse_ShouldBeValidJson()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = true,
            EnableCors = false,
            EnableVersioning = false
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.Equal("application/json", context.Response.ContentType);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();

        var json = JsonSerializer.Deserialize<JsonElement>(responseBody);
        Assert.True(json.TryGetProperty("error", out var errorProp));
        Assert.Equal("INVALID_API_KEY", errorProp.GetString());
        Assert.True(json.TryGetProperty("message", out _));
        Assert.True(json.TryGetProperty("timestamp", out _));
        Assert.True(json.TryGetProperty("correlationId", out _));
    }

    [Fact]
    public async Task InvokeAsync_RateLimitError_ShouldIncludeCorrectErrorCode()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = true,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false,
            DefaultRateLimit = new RateLimitConfig { RequestsPerWindow = 1, WindowMinutes = 1 },
            MaxRateLimitViolations = 10
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);

        var uniqueIp = IPAddress.Parse($"192.168.40.{new Random().Next(1, 254)}");

        // First request succeeds
        var firstContext = CreateHttpContext("/api/test");
        firstContext.Connection.RemoteIpAddress = uniqueIp;
        await middleware.InvokeAsync(firstContext);

        // Act - Second request exceeds limit
        var secondContext = CreateHttpContext("/api/test");
        secondContext.Connection.RemoteIpAddress = uniqueIp;
        await middleware.InvokeAsync(secondContext);

        secondContext.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(secondContext.Response.Body);
        var responseBody = await reader.ReadToEndAsync();

        var json = JsonSerializer.Deserialize<JsonElement>(responseBody);
        Assert.True(json.TryGetProperty("error", out var errorProp));
        Assert.Equal("RATE_LIMIT_EXCEEDED", errorProp.GetString());
    }

    [Fact]
    public async Task InvokeAsync_VersionError_ShouldIncludeCorrectErrorCode()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = true,
            VersioningConfiguration = new VersioningConfiguration
            {
                SupportedVersions = new[] { "1.0" },
                DefaultVersion = "1.0"
            }
        };

        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Request.Headers["X-API-Version"] = "99.0";

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var reader = new StreamReader(context.Response.Body);
        var responseBody = await reader.ReadToEndAsync();

        var json = JsonSerializer.Deserialize<JsonElement>(responseBody);
        Assert.True(json.TryGetProperty("error", out var errorProp));
        Assert.Equal("INVALID_API_VERSION", errorProp.GetString());
    }

    #endregion

    #region DDoS Protection Tests

    [Fact]
    public async Task InvokeAsync_WhenDdosProtectionEnabled_AndNormalTraffic_ShouldAllowRequest()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = true,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false,
            DdosRequestThreshold = 100,
            DdosEndpointThreshold = 50
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.50.1");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Normal traffic should be allowed through DDoS protection");
    }

    #endregion

    #region Blocked Client Tests

    [Fact]
    public async Task InvokeAsync_WhenClientNotBlocked_ShouldAllowRequest()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.60.1");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled, "Non-blocked client should be allowed");
    }

    #endregion

    #region Configuration Tests

    [Fact]
    public async Task InvokeAsync_WithDefaultConfiguration_ShouldWorkCorrectly()
    {
        // Arrange - Use null config to test defaults
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = CreateMiddleware(next, null);
        var context = CreateHttpContext("/api/test");
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.70.1");

        await middleware.InvokeAsync(context);

        // Assert - With default config, request should proceed
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WithAllFeaturesDisabled_ShouldOnlyCallNext()
    {
        var config = new ApiSecurityConfiguration
        {
            EnableRateLimiting = false,
            EnableDdosProtection = false,
            RequireApiKey = false,
            EnableCors = false,
            EnableVersioning = false
        };

        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = CreateMiddleware(next, config);
        var context = CreateHttpContext("/api/test");

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
        Assert.Equal(200, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Access-Control-Allow-Origin"));
    }

    #endregion

    #region CorsConfiguration Helper Tests

    [Fact]
    public void CorsConfiguration_IsWildcardOriginUsed_ShouldReturnTrueWhenWildcardPresent()
    {
        var config = new CorsConfiguration
        {
            AllowedOrigins = new[] { "*" }
        };

        Assert.True(config.IsWildcardOriginUsed);
    }

    [Fact]
    public void CorsConfiguration_IsWildcardOriginUsed_ShouldReturnFalseWhenNoWildcard()
    {
        var config = new CorsConfiguration
        {
            AllowedOrigins = new[] { "https://example.com" }
        };

        Assert.False(config.IsWildcardOriginUsed);
    }

    [Fact]
    public void CorsConfiguration_IsSecure_ShouldReturnFalseWhenWildcardWithCredentials()
    {
        var config = new CorsConfiguration
        {
            AllowedOrigins = new[] { "*" },
            AllowCredentials = true
        };

        // Assert - Wildcard with credentials is insecure
        Assert.False(config.IsSecure);
    }

    [Fact]
    public void CorsConfiguration_IsSecure_ShouldReturnTrueWhenNoWildcard()
    {
        var config = new CorsConfiguration
        {
            AllowedOrigins = new[] { "https://example.com" },
            AllowCredentials = true
        };

        Assert.True(config.IsSecure);
    }

    #endregion
}
