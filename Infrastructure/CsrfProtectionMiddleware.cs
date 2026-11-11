using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Stateless double-submit-cookie CSRF protection for state-changing requests.
///
/// The API authenticates exclusively via the <c>Authorization: Bearer</c>
/// header (Program.cs default scheme = JWT bearer; the only other token source
/// is the <c>access_token</c> query for SignalR hubs). A bearer token in a
/// custom header is not an ambient credential — the browser never attaches it
/// automatically and a cross-site page cannot set it — so this layer is
/// defense-in-depth, not the primary control.
///
/// The pattern is the classic double-submit cookie: a random token is written
/// to a JavaScript-readable cookie (<c>XSRF-TOKEN</c>) and the SPA echoes the
/// same value in the <c>X-XSRF-TOKEN</c> header on every state-changing
/// request. The middleware accepts the request only when cookie == header.
/// A cross-site attacker can neither read the cookie (same-origin policy) nor
/// set the header (CORS), so it cannot satisfy both halves. The token is a
/// plain random value with no link to the authenticated principal, so it
/// survives login, logout, MFA, OAuth, refresh, and impersonation unchanged —
/// no rotation, priming, or per-identity binding required.
/// </summary>
public static class CsrfDoubleSubmit
{
    private const int TokenByteLength = 32;

    /// <summary>Generate a fresh random double-submit token (hex-encoded).</summary>
    public static string GenerateToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenByteLength));

    /// <summary>
    /// Return the token bound to this client, issuing a fresh one if the
    /// request carries no <c>XSRF-TOKEN</c> cookie yet. Always (re)writes the
    /// cookie so the SPA and the cookie stay in lock-step, and returns the
    /// value the SPA must echo in the <c>X-XSRF-TOKEN</c> header.
    /// </summary>
    public static string IssueToken(HttpContext context, CsrfProtectionOptions options)
    {
        var existing = context.Request.Cookies[options.CookieName];
        var token = string.IsNullOrEmpty(existing) ? GenerateToken() : existing;

        context.Response.Cookies.Append(options.CookieName, token, new CookieOptions
        {
            // Must stay readable by JavaScript so the SPA can echo it in the header.
            HttpOnly = options.CookieHttpOnly,
            // SameAsRequest semantics: Secure on HTTPS (prod, behind the TLS
            // proxy whose scheme ForwardedHeaders surfaces), plain on the HTTP
            // dev/e2e stacks. Avoids the "SecurePolicy = Always but request is
            // not SSL" rejection without an environment switch.
            Secure = context.Request.IsHttps,
            SameSite = options.CookieSameSite,
            Path = "/",
        });

        return token;
    }

    /// <summary>
    /// Constant-time check that the request's <c>X-XSRF-TOKEN</c> header matches
    /// its <c>XSRF-TOKEN</c> cookie. Both must be present and equal.
    /// </summary>
    public static bool IsValid(HttpContext context, CsrfProtectionOptions options)
    {
        var cookieToken = context.Request.Cookies[options.CookieName];
        var headerToken = context.Request.Headers[options.HeaderName].ToString();

        if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(cookieToken),
            Encoding.UTF8.GetBytes(headerToken));
    }
}

/// <summary>
/// Validates the double-submit CSRF token on state-changing requests. Safe
/// methods (GET/HEAD/OPTIONS/TRACE), excluded paths, SignalR hubs, and
/// API-key (service-to-service) requests are passed through untouched.
/// </summary>
public class CsrfProtectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CsrfProtectionMiddleware> _logger;
    private readonly CsrfProtectionOptions _options;

    private static readonly HashSet<string> StateChangingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "POST",
        "PUT",
        "DELETE",
        "PATCH"
    };

    public CsrfProtectionMiddleware(
        RequestDelegate next,
        ILogger<CsrfProtectionMiddleware> logger,
        CsrfProtectionOptions options)
    {
        _next = next;
        _logger = logger;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!StateChangingMethods.Contains(context.Request.Method))
        {
            await _next(context);
            return;
        }

        if (ShouldSkipValidation(context))
        {
            await _next(context);
            return;
        }

        if (!CsrfDoubleSubmit.IsValid(context, _options))
        {
            await HandleCsrfValidationFailure(context);
            return;
        }

        await _next(context);
    }

    private bool ShouldSkipValidation(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

        // Exact (method, path) exemptions for server-to-server endpoints that
        // authenticate every request themselves (e.g. the Stripe webhook's
        // Stripe-Signature HMAC). Deliberately not a prefix match: a sibling
        // or child route under the same path stays CSRF-gated.
        foreach (var exemption in _options.ExactExemptions)
        {
            if (exemption.Matches(context.Request.Method, context.Request.Path.Value))
            {
                _logger.LogDebug(
                    "Skipping CSRF validation for exact server-to-server exemption: {Method} {Path}",
                    context.Request.Method, path);
                return true;
            }
        }

        foreach (var excludedPath in _options.ExcludedPaths)
        {
            if (path.StartsWith(excludedPath, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogDebug("Skipping CSRF validation for excluded path: {Path}", path);
                return true;
            }
        }

        // SignalR hubs negotiate over the Authorization-less query-string
        // token and never carry ambient cookies for auth.
        if (path.StartsWith("/scraperhub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/notificationhub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/priceupdatehub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/recommendationhub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/schedulinghub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/semanticintelligencehub", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/llmactivityhub", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogDebug("Skipping CSRF validation for SignalR hub: {Path}", path);
            return true;
        }

        // API-key (Python service-to-service) calls don't run in a browser,
        // so the browser-cookie threat CSRF targets does not apply.
        if (context.Request.Headers.ContainsKey("X-API-Key"))
        {
            _logger.LogDebug("Skipping CSRF validation for API key authenticated request: {Path}", path);
            return true;
        }

        return false;
    }

    private async Task HandleCsrfValidationFailure(HttpContext context)
    {
        var clientIp = GetClientIpAddress(context);
        var path = context.Request.Path.Value;
        var method = context.Request.Method;

        _logger.LogWarning(
            "CSRF validation failed. IP: {ClientIP}, Path: {Path}, Method: {Method}",
            clientIp, path, method);

        try
        {
            var structuredLogging = context.RequestServices.GetService<IStructuredLoggingService>();
            var userAgent = context.Request.Headers.UserAgent.ToString();
            var userId = context.User?.Identity?.Name ?? "anonymous";

            structuredLogging?.LogSecurityEvent(
                eventType: "CsrfValidationFailed",
                userId: userId,
                ipAddress: clientIp,
                userAgent: userAgent,
                success: false,
                details: $"CSRF double-submit validation failed for {method} {path}.",
                correlationId: context.TraceIdentifier);
        }
        catch (Exception logEx)
        {
            _logger.LogError(logEx, "Failed to log CSRF validation failure to structured logging");
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";

        var response = new
        {
            error = "CSRF_VALIDATION_FAILED",
            message = "CSRF token validation failed. Please refresh the page and try again.",
            timestamp = DateTime.UtcNow,
            correlationId = context.TraceIdentifier
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }

    private static string GetClientIpAddress(HttpContext context)
    {
        // ForwardedHeaders middleware already processes X-Forwarded-For
        // and updates RemoteIpAddress with the real client IP.
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

public class CsrfProtectionOptions
{
    /// <summary>
    /// Paths that skip CSRF validation. Empty by default — <c>Program.cs</c>
    /// is the single source of truth for which prefixes are excluded (auth,
    /// python-callback, health, hangfire, SignalR hubs).
    /// </summary>
    public List<string> ExcludedPaths { get; set; } = new();

    /// <summary>
    /// Exact (method, path) pairs that skip CSRF validation. Unlike
    /// <see cref="ExcludedPaths"/> these never match by prefix, so exempting
    /// one server-to-server endpoint cannot silently exempt its siblings.
    /// Use only for endpoints that carry no ambient browser credential and
    /// authenticate every request themselves. Empty by default.
    /// </summary>
    public List<CsrfExactExemption> ExactExemptions { get; set; } = new();

    /// <summary>
    /// Whether CSRF protection is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Cookie name carrying the double-submit token.
    /// </summary>
    public string CookieName { get; set; } = "XSRF-TOKEN";

    /// <summary>
    /// Header name the SPA echoes the token in.
    /// </summary>
    public string HeaderName { get; set; } = "X-XSRF-TOKEN";

    /// <summary>
    /// Whether the token cookie is HTTP-only. Must be false: the SPA reads the
    /// cookie value via JavaScript to echo it in the header.
    /// </summary>
    public bool CookieHttpOnly { get; set; } = false;

    /// <summary>
    /// SameSite policy for the token cookie.
    /// </summary>
    public SameSiteMode CookieSameSite { get; set; } = SameSiteMode.Strict;
}

/// <summary>
/// One exact CSRF exemption: a single HTTP method on a single path. The path
/// compares case-insensitively (ASP.NET Core routing is case-insensitive, so
/// a differently-cased spelling reaches the same action) but otherwise
/// exactly: no prefix, no trailing slash, no child route.
/// </summary>
public sealed record CsrfExactExemption(string Method, string Path)
{
    public bool Matches(string? method, string? path) =>
        string.Equals(method, Method, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(path, Path, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Extension methods for CSRF protection middleware.
/// </summary>
public static class CsrfProtectionMiddlewareExtensions
{
    /// <summary>
    /// Adds the double-submit CSRF protection middleware to the pipeline.
    /// </summary>
    public static IApplicationBuilder UseCsrfProtection(
        this IApplicationBuilder builder,
        Action<CsrfProtectionOptions>? configureOptions = null)
    {
        var options = new CsrfProtectionOptions();
        configureOptions?.Invoke(options);

        if (!options.Enabled)
        {
            return builder;
        }

        return builder.UseMiddleware<CsrfProtectionMiddleware>(options);
    }
}
