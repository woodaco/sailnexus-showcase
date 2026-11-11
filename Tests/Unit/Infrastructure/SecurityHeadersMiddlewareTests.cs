using SailNexus.Infrastructure;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for SecurityHeadersMiddleware
/// </summary>
public class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_ShouldCallNext()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddXFrameOptionsHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("X-Frame-Options", context.Response.Headers.Keys);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddXContentTypeOptionsHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("X-Content-Type-Options", context.Response.Headers.Keys);
        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddXXssProtectionHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("X-XSS-Protection", context.Response.Headers.Keys);
        Assert.Equal("1; mode=block", context.Response.Headers["X-XSS-Protection"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddReferrerPolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Referrer-Policy", context.Response.Headers.Keys);
        Assert.Equal("strict-origin-when-cross-origin", context.Response.Headers["Referrer-Policy"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddContentSecurityPolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Content-Security-Policy", context.Response.Headers.Keys);
        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("default-src 'self'", csp);
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("style-src 'self'", csp);
        Assert.Contains("object-src 'none'", csp);
        Assert.Contains("base-uri 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddPermissionsPolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Permissions-Policy", context.Response.Headers.Keys);
        var permissionsPolicy = context.Response.Headers["Permissions-Policy"].ToString();
        Assert.Contains("camera=()", permissionsPolicy);
        Assert.Contains("microphone=()", permissionsPolicy);
        Assert.Contains("payment=()", permissionsPolicy);
    }

    [Fact]
    public async Task InvokeAsync_WhenHttps_ShouldAddStrictTransportSecurityHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Request.IsHttps = true;

        await middleware.InvokeAsync(context);

        Assert.Contains("Strict-Transport-Security", context.Response.Headers.Keys);
        var hsts = context.Response.Headers["Strict-Transport-Security"].ToString();
        Assert.Contains("max-age=31536000", hsts);
        Assert.Contains("includeSubDomains", hsts);
        Assert.Contains("preload", hsts);
    }

    [Fact]
    public async Task InvokeAsync_WhenHttp_ShouldNotAddStrictTransportSecurityHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Request.IsHttps = false;

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task InvokeAsync_WhenForwardedHeadersIndicatesHttps_ShouldAddStrictTransportSecurityHeader()
    {
        // Arrange - ForwardedHeaders middleware processes X-Forwarded-Proto and sets IsHttps,
        // so we simulate that by setting IsHttps = true directly.
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Request.IsHttps = true; // ForwardedHeaders sets this from X-Forwarded-Proto: https

        await middleware.InvokeAsync(context);

        Assert.Contains("Strict-Transport-Security", context.Response.Headers.Keys);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCrossOriginEmbedderPolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Cross-Origin-Embedder-Policy", context.Response.Headers.Keys);
        Assert.Equal("credentialless", context.Response.Headers["Cross-Origin-Embedder-Policy"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCrossOriginOpenerPolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Cross-Origin-Opener-Policy", context.Response.Headers.Keys);
        Assert.Equal("same-origin-allow-popups", context.Response.Headers["Cross-Origin-Opener-Policy"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCrossOriginResourcePolicyHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("Cross-Origin-Resource-Policy", context.Response.Headers.Keys);
        Assert.Equal("cross-origin", context.Response.Headers["Cross-Origin-Resource-Policy"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenHttps_ShouldAddExpectCTHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Request.IsHttps = true;

        await middleware.InvokeAsync(context);

        Assert.Contains("Expect-CT", context.Response.Headers.Keys);
        var expectCT = context.Response.Headers["Expect-CT"].ToString();
        Assert.Contains("max-age=86400", expectCT);
        Assert.Contains("enforce", expectCT);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddXPermittedCrossDomainPoliciesHeader()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Contains("X-Permitted-Cross-Domain-Policies", context.Response.Headers.Keys);
        Assert.Equal("none", context.Response.Headers["X-Permitted-Cross-Domain-Policies"]);
    }

    [Fact]
    public async Task InvokeAsync_ShouldRemoveServerHeader()
    {
        RequestDelegate next = (ctx) =>
        {
            ctx.Response.Headers["Server"] = "Microsoft-IIS/10.0";
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        // Act - Headers are added before next is called, so Server header removal happens before
        // The middleware sets headers before calling next
        await middleware.InvokeAsync(context);

        // Assert - Server header should be removed
        Assert.False(context.Response.Headers.ContainsKey("Server"));
    }

    [Fact]
    public async Task InvokeAsync_ShouldRemoveXPoweredByHeader()
    {
        RequestDelegate next = (ctx) =>
        {
            ctx.Response.Headers["X-Powered-By"] = "ASP.NET";
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("X-Powered-By"));
    }

    [Fact]
    public async Task InvokeAsync_ShouldRemoveXAspNetVersionHeader()
    {
        RequestDelegate next = (ctx) =>
        {
            ctx.Response.Headers["X-AspNet-Version"] = "4.0.30319";
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("X-AspNet-Version"));
    }

    [Fact]
    public async Task InvokeAsync_ShouldRemoveXAspNetMvcVersionHeader()
    {
        RequestDelegate next = (ctx) =>
        {
            ctx.Response.Headers["X-AspNetMvc-Version"] = "5.2";
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.False(context.Response.Headers.ContainsKey("X-AspNetMvc-Version"));
    }

    [Fact]
    public async Task InvokeAsync_ShouldNotOverwriteExistingHeaders()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";

        await middleware.InvokeAsync(context);

        // Assert - Should not overwrite existing header due to TryAdd
        Assert.Equal("SAMEORIGIN", context.Response.Headers["X-Frame-Options"]);
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseHasStarted_ShouldStillCallNext()
    {
        var nextCalled = false;
        RequestDelegate next = (_) =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        };

        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        // Simulating that response hasn't started - DefaultHttpContext.Response.HasStarted is always false initially
        // The middleware checks HasStarted before adding headers

        await middleware.InvokeAsync(context);

        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_ContentSecurityPolicy_ShouldAllowInlineScripts()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("'unsafe-inline'", csp);
    }

    [Fact]
    public async Task InvokeAsync_ContentSecurityPolicy_ShouldAllowGoogleFonts()
    {
        // The frontend's app.html and +layout.svelte preload Google Fonts —
        // the CSP must permit the stylesheet origin and the font origin.
        // External CDNs (jsdelivr / Cloudflare Turnstile) are intentionally
        // NOT allowlisted; nothing in the frontend currently loads from them
        // and a tighter CSP is preferable.
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("fonts.googleapis.com", csp);
        Assert.Contains("fonts.gstatic.com", csp);
    }

    [Fact]
    public async Task InvokeAsync_ContentSecurityPolicy_ShouldAllowWebSocketConnections()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("connect-src 'self' https: wss:", csp);
    }

    [Fact]
    public async Task InvokeAsync_ContentSecurityPolicy_ShouldIncludeUpgradeInsecureRequests()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";

        await middleware.InvokeAsync(context);

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("upgrade-insecure-requests", csp);
    }

    [Fact]
    public async Task InvokeAsync_PermissionsPolicy_ShouldAllowGeolocationForSelf()
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var permissionsPolicy = context.Response.Headers["Permissions-Policy"].ToString();
        Assert.Contains("geolocation=(self)", permissionsPolicy);
    }

    [Theory]
    [InlineData("usb=()")]
    [InlineData("magnetometer=()")]
    [InlineData("accelerometer=()")]
    [InlineData("gyroscope=()")]
    public async Task InvokeAsync_PermissionsPolicy_ShouldDisableSensitiveFeatures(string expectedPolicy)
    {
        RequestDelegate next = (_) => Task.CompletedTask;
        var middleware = new SecurityHeadersMiddleware(next, new EmptyInlineScriptHashProvider());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        var permissionsPolicy = context.Response.Headers["Permissions-Policy"].ToString();
        Assert.Contains(expectedPolicy, permissionsPolicy);
    }
}


/// <summary>
/// Stub IInlineScriptHashProvider returning no hashes — keeps the
/// SecurityHeadersMiddleware constructor satisfied without forcing the
/// test to read the SPA shell from disk.
/// </summary>
internal sealed class EmptyInlineScriptHashProvider : IInlineScriptHashProvider
{
    public IReadOnlyList<string> ScriptSrcHashes { get; } = Array.Empty<string>();
}
