using Moq;
using SailNexus.Infrastructure;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for CsrfProtectionMiddleware / CsrfDoubleSubmit covering the
/// double-submit comparison, every ShouldSkipValidation branch (safe methods,
/// excluded path prefixes, SignalR hubs, API-key service calls) and the exact
/// 403 error envelope the SPA keys its retry on.
/// </summary>
public class CsrfProtectionMiddlewareTests
{
    private const string CookieName = "XSRF-TOKEN";
    private const string HeaderName = "X-XSRF-TOKEN";
    private const string TraceId = "trace-abc-123";

    private readonly Mock<ILogger<CsrfProtectionMiddleware>> _logger = new();
    private readonly Mock<IStructuredLoggingService> _structuredLogging = new();
    private readonly IServiceProvider _services;

    private int _nextCallCount;

    public CsrfProtectionMiddlewareTests()
    {
        var collection = new ServiceCollection();
        collection.AddSingleton(_structuredLogging.Object);
        _services = collection.BuildServiceProvider();
    }

    private RequestDelegate CountingNext => _ =>
    {
        _nextCallCount++;
        return Task.CompletedTask;
    };

    private CsrfProtectionMiddleware CreateMiddleware(CsrfProtectionOptions? options = null) =>
        new(CountingNext, _logger.Object, options ?? new CsrfProtectionOptions());

    private DefaultHttpContext CreateContext(
        string method,
        string path = "/api/boats",
        string? cookieToken = null,
        string? headerToken = null,
        bool isHttps = false,
        string? apiKey = null,
        IPAddress? remoteIp = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.IsHttps = isHttps;
        context.TraceIdentifier = TraceId;
        context.Response.Body = new MemoryStream();
        context.RequestServices = _services;

        if (cookieToken is not null)
        {
            context.Request.Headers.Cookie = $"{CookieName}={cookieToken}";
        }

        if (headerToken is not null)
        {
            context.Request.Headers[HeaderName] = headerToken;
        }

        if (apiKey is not null)
        {
            context.Request.Headers["X-API-Key"] = apiKey;
        }

        if (remoteIp is not null)
        {
            context.Connection.RemoteIpAddress = remoteIp;
        }

        return context;
    }

    private static string ReadBody(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8, leaveOpen: true);
        return reader.ReadToEnd();
    }

    // ------------------------------------------------------------------
    // Happy path
    // ------------------------------------------------------------------

    [Fact]
    public async Task InvokeAsync_MatchingCookieAndHeader_CallsNextOnceAndLeavesStatus200()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: "abc123", headerToken: "abc123");

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
        Assert.Equal(string.Empty, ReadBody(context));
    }

    // ------------------------------------------------------------------
    // Rejection + the exact 403 envelope
    // ------------------------------------------------------------------

    [Fact]
    public async Task InvokeAsync_MismatchedTokens_ShortCircuitsWith403Json()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: "abc123", headerToken: "abc124");

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
    }

    [Fact]
    public async Task InvokeAsync_MismatchedTokens_WritesExactErrorEnvelope()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: "abc123", headerToken: "abc124");

        await middleware.InvokeAsync(context);

        using var doc = JsonDocument.Parse(ReadBody(context));
        var root = doc.RootElement;

        Assert.Equal(
            new[] { "correlationId", "error", "message", "timestamp" },
            root.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());

        // The SPA keys its CSRF recovery on this literal error code
        // (frontend/src/lib/services/apiService.ts -> invalidateCsrfToken).
        Assert.Equal("CSRF_VALIDATION_FAILED", root.GetProperty("error").GetString());
        Assert.Equal(
            "CSRF token validation failed. Please refresh the page and try again.",
            root.GetProperty("message").GetString());
        Assert.Equal(TraceId, root.GetProperty("correlationId").GetString());
        Assert.True(root.GetProperty("timestamp").TryGetDateTime(out _));
    }

    [Fact]
    public async Task InvokeAsync_MismatchedTokens_LogsSecurityEventWithExactArguments()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext(
            "DELETE",
            path: "/api/boats/9",
            cookieToken: "abc123",
            headerToken: "nope",
            remoteIp: IPAddress.Parse("203.0.113.7"));
        context.Request.Headers.UserAgent = "SailNexusSPA/1.0";

        await middleware.InvokeAsync(context);

        _structuredLogging.Verify(s => s.LogSecurityEvent(
            "CsrfValidationFailed",
            "anonymous",
            "203.0.113.7",
            "SailNexusSPA/1.0",
            false,
            "CSRF double-submit validation failed for DELETE /api/boats/9.",
            TraceId), Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_StructuredLoggingThrows_StillReturns403Envelope()
    {
        _structuredLogging
            .Setup(s => s.LogSecurityEvent(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new InvalidOperationException("sink down"));

        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: "abc123", headerToken: "abc124");

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
        using var doc = JsonDocument.Parse(ReadBody(context));
        Assert.Equal("CSRF_VALIDATION_FAILED", doc.RootElement.GetProperty("error").GetString());
    }

    [Theory]
    // cookie present, header absent
    [InlineData("abc123", null)]
    // header present, cookie absent
    [InlineData(null, "abc123")]
    // neither present
    [InlineData(null, null)]
    // both present but empty — empty must never count as a match
    [InlineData("", "")]
    [InlineData("", "abc123")]
    [InlineData("abc123", "")]
    // length mismatch: a StartsWith/prefix refactor of FixedTimeEquals must fail
    [InlineData("abc", "abcdef")]
    [InlineData("abcdef", "abc")]
    // case must matter — hex tokens are compared byte-for-byte
    [InlineData("ABC123", "abc123")]
    public async Task InvokeAsync_InvalidTokenPairs_Return403AndSkipNext(string? cookie, string? header)
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: cookie, headerToken: header);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_FullLengthHexTokenPair_IsAccepted()
    {
        var token = CsrfDoubleSubmit.GenerateToken();
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", cookieToken: token, headerToken: token);

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    // ------------------------------------------------------------------
    // Method gating
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    [InlineData("TRACE")]
    public async Task InvokeAsync_SafeMethodsWithoutTokens_PassThrough(string method)
    {
        var middleware = CreateMiddleware();
        var context = CreateContext(method);

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_SafeMethodWithMismatchedTokens_IsStillNotGated()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("GET", cookieToken: "abc", headerToken: "xyz");

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    // method matching is case-insensitive, so lowercase must still be gated
    [InlineData("post")]
    [InlineData("Patch")]
    public async Task InvokeAsync_StateChangingMethodsWithoutTokens_Return403(string method)
    {
        var middleware = CreateMiddleware();
        var context = CreateContext(method);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    // ------------------------------------------------------------------
    // SignalR hub skip-list
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("/scraperhub")]
    [InlineData("/notificationhub")]
    [InlineData("/priceupdatehub")]
    [InlineData("/recommendationhub")]
    [InlineData("/schedulinghub")]
    [InlineData("/semanticintelligencehub")]
    [InlineData("/llmactivityhub")]
    [InlineData("/ScraperHub/negotiate")]
    [InlineData("/NotificationHub/negotiate")]
    [InlineData("/PriceUpdateHub/negotiate")]
    [InlineData("/RecommendationHub/negotiate")]
    [InlineData("/SchedulingHub/negotiate")]
    [InlineData("/SemanticIntelligenceHub/negotiate")]
    [InlineData("/LlmActivityHub/negotiate")]
    public async Task InvokeAsync_SignalRHubPaths_SkipValidation(string path)
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Theory]
    // a hub name that is not on the list must be gated
    [InlineData("/adminhub/negotiate")]
    // the hub prefixes are anchored at the start of the path, not anywhere in it
    [InlineData("/api/proxy/scraperhub")]
    public async Task InvokeAsync_NonHubPaths_AreStillGated(string path)
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    // ------------------------------------------------------------------
    // API-key (service-to-service) bypass
    // ------------------------------------------------------------------

    [Fact]
    public async Task InvokeAsync_WithApiKeyHeader_SkipsValidation()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", path: "/api/anything", apiKey: "whatever");

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_SameRequestWithoutApiKeyHeader_Returns403()
    {
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", path: "/api/anything");

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_ApiKeyHeaderPresentButEmpty_StillSkipsValidation()
    {
        // The check is ContainsKey, not a value check — presence alone bypasses.
        var middleware = CreateMiddleware();
        var context = CreateContext("POST", path: "/api/anything", apiKey: "");

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    // ------------------------------------------------------------------
    // ExcludedPaths
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth")]
    // matching is case-insensitive against the lowercased request path
    [InlineData("/API/AUTH/login")]
    public async Task InvokeAsync_ExcludedPathPrefix_SkipsValidation(string path)
    {
        var options = new CsrfProtectionOptions { ExcludedPaths = { "/api/auth" } };
        var middleware = CreateMiddleware(options);
        var context = CreateContext("POST", path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Theory]
    // contains the excluded prefix but does not START with it — must be gated
    [InlineData("/v1/api/auth/login")]
    [InlineData("/api/boats")]
    public async Task InvokeAsync_PathNotStartingWithExcludedPrefix_Returns403(string path)
    {
        var options = new CsrfProtectionOptions { ExcludedPaths = { "/api/auth" } };
        var middleware = CreateMiddleware(options);
        var context = CreateContext("POST", path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_MultipleExcludedPaths_AnyMatchSkips()
    {
        var options = new CsrfProtectionOptions
        {
            ExcludedPaths = { "/api/auth", "/health", "/hangfire" }
        };
        var middleware = CreateMiddleware(options);

        foreach (var path in new[] { "/api/auth/x", "/health", "/hangfire/jobs" })
        {
            var context = CreateContext("POST", path: path);
            await middleware.InvokeAsync(context);
            Assert.Equal(200, context.Response.StatusCode);
        }

        Assert.Equal(3, _nextCallCount);
    }

    // ------------------------------------------------------------------
    // ExactExemptions (S02 / FIND-110: the Stripe webhook)
    // ------------------------------------------------------------------

    private const string WebhookPath = "/api/subscription/webhook";

    private static CsrfProtectionOptions WebhookExemptOptions() => new()
    {
        ExcludedPaths = { "/api/auth" },
        ExactExemptions = { new CsrfExactExemption("POST", WebhookPath) },
    };

    [Theory]
    [InlineData("POST", WebhookPath)]
    // routing is case-insensitive, so a differently-cased spelling reaches the same action
    [InlineData("post", "/API/Subscription/Webhook")]
    public async Task InvokeAsync_ExactExemption_SkipsValidationWithoutATokenPair(string method, string path)
    {
        var middleware = CreateMiddleware(WebhookExemptOptions());
        var context = CreateContext(method, path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Theory]
    // other state-changing methods on the exempt path stay gated
    [InlineData("PUT", WebhookPath)]
    [InlineData("DELETE", WebhookPath)]
    [InlineData("PATCH", WebhookPath)]
    // exact, not a prefix: children, siblings, trailing slash and look-alikes stay gated
    [InlineData("POST", WebhookPath + "/")]
    [InlineData("POST", WebhookPath + "/replay")]
    [InlineData("POST", WebhookPath + "s")]
    [InlineData("POST", "/api/subscription/webhook2")]
    [InlineData("POST", "/api/subscription")]
    [InlineData("POST", "/api/subscription/checkout")]
    [InlineData("POST", "/api/subscription/cancel")]
    [InlineData("POST", "/v1" + WebhookPath)]
    public async Task InvokeAsync_NotTheExactExemption_IsStillGated(string method, string path)
    {
        var middleware = CreateMiddleware(WebhookExemptOptions());
        var context = CreateContext(method, path: path);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WithoutTheExemption_TheWebhookPathIsGated()
    {
        // FIND-110: the pre-S02 configuration (prefix exclusions only) answered
        // every Stripe delivery 403 before the signature check could run.
        var middleware = CreateMiddleware(new CsrfProtectionOptions { ExcludedPaths = { "/api/auth" } });
        var context = CreateContext("POST", path: WebhookPath);

        await middleware.InvokeAsync(context);

        Assert.Equal(0, _nextCallCount);
        Assert.Equal(403, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("POST", WebhookPath, true)]
    [InlineData("POST", "/API/SUBSCRIPTION/WEBHOOK", true)]
    [InlineData("PUT", WebhookPath, false)]
    [InlineData("POST", WebhookPath + "/", false)]
    [InlineData("POST", "/api/subscription", false)]
    [InlineData(null, WebhookPath, false)]
    [InlineData("POST", null, false)]
    public void ExactExemption_Matches_OnlyTheExactMethodAndPath(string? method, string? path, bool expected)
    {
        var exemption = new CsrfExactExemption("POST", WebhookPath);

        Assert.Equal(expected, exemption.Matches(method, path));
    }

    [Fact]
    public async Task Options_Defaults_MatchTheSpaContract()
    {
        var options = new CsrfProtectionOptions();

        Assert.Empty(options.ExcludedPaths);
        Assert.Empty(options.ExactExemptions);
        Assert.True(options.Enabled);
        Assert.Equal("XSRF-TOKEN", options.CookieName);
        Assert.Equal("X-XSRF-TOKEN", options.HeaderName);
        // Must stay false: the SPA reads the cookie from JavaScript.
        Assert.False(options.CookieHttpOnly);
        Assert.Equal(SameSiteMode.Strict, options.CookieSameSite);
    }

    [Fact]
    public async Task InvokeAsync_CustomCookieAndHeaderNames_AreHonoured()
    {
        var options = new CsrfProtectionOptions
        {
            CookieName = "CUSTOM-COOKIE",
            HeaderName = "X-CUSTOM-HEADER"
        };
        var middleware = CreateMiddleware(options);

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/boats";
        context.Response.Body = new MemoryStream();
        context.RequestServices = _services;
        context.Request.Headers.Cookie = "CUSTOM-COOKIE=tok";
        context.Request.Headers["X-CUSTOM-HEADER"] = "tok";

        await middleware.InvokeAsync(context);

        Assert.Equal(1, _nextCallCount);
        Assert.Equal(200, context.Response.StatusCode);

        // The default names must NOT be consulted once they are overridden.
        var wrong = CreateContext("POST", cookieToken: "tok", headerToken: "tok");
        await middleware.InvokeAsync(wrong);
        Assert.Equal(403, wrong.Response.StatusCode);
    }

    // ------------------------------------------------------------------
    // CsrfDoubleSubmit.GenerateToken / IssueToken / IsValid
    // ------------------------------------------------------------------

    [Fact]
    public void GenerateToken_Returns64CharUppercaseHex()
    {
        var token = CsrfDoubleSubmit.GenerateToken();

        Assert.Equal(64, token.Length);
        Assert.Matches("^[0-9A-F]{64}$", token);
    }

    [Fact]
    public void GenerateToken_ProducesDistinctValues()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => CsrfDoubleSubmit.GenerateToken()).ToList();

        Assert.Equal(200, tokens.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void IssueToken_WithoutExistingCookie_MintsTokenAndSetsCookieAttributes()
    {
        var options = new CsrfProtectionOptions();
        var context = new DefaultHttpContext();

        var token = CsrfDoubleSubmit.IssueToken(context, options);

        Assert.Matches("^[0-9A-F]{64}$", token);

        var setCookie = Assert.Single(context.Response.Headers.SetCookie.ToArray())!;
        Assert.StartsWith($"XSRF-TOKEN={token};", setCookie);
        Assert.Contains("path=/", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        // Must remain JS-readable.
        Assert.DoesNotContain("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IssueToken_WithExistingCookie_ReturnsItUnchangedAndReWritesIt()
    {
        var options = new CsrfProtectionOptions();
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "XSRF-TOKEN=existing";

        var token = CsrfDoubleSubmit.IssueToken(context, options);

        Assert.Equal("existing", token);
        var setCookie = Assert.Single(context.Response.Headers.SetCookie.ToArray())!;
        Assert.StartsWith("XSRF-TOKEN=existing;", setCookie);
    }

    [Fact]
    public void IssueToken_IsIdempotentForAClientThatAlreadyHasACookie()
    {
        var options = new CsrfProtectionOptions();
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "XSRF-TOKEN=existing";

        var first = CsrfDoubleSubmit.IssueToken(context, options);
        var second = CsrfDoubleSubmit.IssueToken(context, options);

        Assert.Equal(first, second);
        Assert.Equal("existing", second);
    }

    [Fact]
    public void IssueToken_WithEmptyExistingCookie_MintsAFreshToken()
    {
        var options = new CsrfProtectionOptions();
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "XSRF-TOKEN=";

        var token = CsrfDoubleSubmit.IssueToken(context, options);

        Assert.Matches("^[0-9A-F]{64}$", token);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IssueToken_SetsSecureFlagFromRequestScheme(bool isHttps)
    {
        var options = new CsrfProtectionOptions();
        var context = new DefaultHttpContext();
        context.Request.IsHttps = isHttps;

        CsrfDoubleSubmit.IssueToken(context, options);

        var setCookie = Assert.Single(context.Response.Headers.SetCookie.ToArray())!;
        Assert.Equal(isHttps, setCookie.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IssueToken_HonoursCustomCookieName()
    {
        var options = new CsrfProtectionOptions { CookieName = "MY-CSRF" };
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = "MY-CSRF=preset";

        var token = CsrfDoubleSubmit.IssueToken(context, options);

        Assert.Equal("preset", token);
        var setCookie = Assert.Single(context.Response.Headers.SetCookie.ToArray())!;
        Assert.StartsWith("MY-CSRF=preset;", setCookie);
    }

    [Fact]
    public void IssueToken_ThenIsValid_RoundTripsWhenTheSpaEchoesTheToken()
    {
        var options = new CsrfProtectionOptions();
        var issuing = new DefaultHttpContext();
        var token = CsrfDoubleSubmit.IssueToken(issuing, options);

        var next = new DefaultHttpContext();
        next.Request.Headers.Cookie = $"XSRF-TOKEN={token}";
        next.Request.Headers["X-XSRF-TOKEN"] = token;

        Assert.True(CsrfDoubleSubmit.IsValid(next, options));
    }

    [Fact]
    public void IsValid_IsFalseWhenTheEchoedTokenIsOffByOneCharacter()
    {
        var options = new CsrfProtectionOptions();
        var issuing = new DefaultHttpContext();
        var token = CsrfDoubleSubmit.IssueToken(issuing, options);
        var tampered = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');

        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"XSRF-TOKEN={token}";
        context.Request.Headers["X-XSRF-TOKEN"] = tampered;

        Assert.False(CsrfDoubleSubmit.IsValid(context, options));
    }

    // ------------------------------------------------------------------
    // UseCsrfProtection pipeline extension
    // ------------------------------------------------------------------

    [Fact]
    public async Task UseCsrfProtection_WhenDisabled_DoesNotRegisterTheMiddleware()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var provider = services.BuildServiceProvider();

        var terminalCalls = 0;
        var app = new ApplicationBuilder(provider);
        app.UseCsrfProtection(o => o.Enabled = false);
        app.Run(_ => { terminalCalls++; return Task.CompletedTask; });
        var pipeline = app.Build();

        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Method = "POST";
        context.Request.Path = "/api/boats";
        context.Response.Body = new MemoryStream();

        await pipeline(context);

        Assert.Equal(1, terminalCalls);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task UseCsrfProtection_WhenEnabled_GatesTheRequest()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_structuredLogging.Object);
        var provider = services.BuildServiceProvider();

        var terminalCalls = 0;
        var app = new ApplicationBuilder(provider);
        app.UseCsrfProtection();
        app.Run(_ => { terminalCalls++; return Task.CompletedTask; });
        var pipeline = app.Build();

        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Method = "POST";
        context.Request.Path = "/api/boats";
        context.Response.Body = new MemoryStream();

        await pipeline(context);

        Assert.Equal(0, terminalCalls);
        Assert.Equal(403, context.Response.StatusCode);
    }
}
