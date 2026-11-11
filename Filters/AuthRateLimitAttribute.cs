using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.Infrastructure;

namespace SailNexus.Filters;

/// <summary>
/// Rate limiting attribute for authentication endpoints to prevent brute force attacks.
/// Uses sliding window rate limiting with Redis backend for distributed tracking.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public class AuthRateLimitAttribute : Attribute, IAsyncActionFilter
{
    private readonly int _limit;
    private readonly int _windowMinutes;
    private readonly string _policyName;
    private readonly bool _useEmailKey;

    /// <summary>
    /// Creates a rate limit for authentication endpoints.
    /// </summary>
    /// <param name="limit">Maximum number of requests allowed in the time window</param>
    /// <param name="windowMinutes">Time window in minutes</param>
    /// <param name="policyName">Name of the rate limit policy for logging and tracking</param>
    /// <param name="useEmailKey">If true, includes email from request body in the rate limit key (for password reset)</param>
    public AuthRateLimitAttribute(int limit, int windowMinutes, string policyName, bool useEmailKey = false)
    {
        _limit = limit;
        _windowMinutes = windowMinutes;
        _policyName = policyName;
        _useEmailKey = useEmailKey;
    }

    public virtual async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Skip every auth rate limiter when running under any test
        // environment (Testing or E2E — see HostEnvironmentExtensions),
        // OR when RateLimiting:EnableRateLimiting is explicitly set to
        // false in configuration. Production rules (5 logins / 15 min /
        // IP credential-stuffing protection) are unchanged. Mirrors the
        // gate used by RateLimitingMiddleware so both rate-limit layers
        // (IP/user/global middleware AND per-action auth attributes)
        // toggle on the same switch.
        var environment = context.HttpContext.RequestServices.GetService<IHostEnvironment>();
        var configuration = context.HttpContext.RequestServices.GetService<IConfiguration>();
        var rateLimitingEnabledStr = configuration?["RateLimiting:EnableRateLimiting"];
        var rateLimitingDisabledByConfig = string.Equals(
            rateLimitingEnabledStr, "false", StringComparison.OrdinalIgnoreCase);
        if ((environment?.IsAnyTestEnvironment() ?? false) || rateLimitingDisabledByConfig)
        {
            await next();
            return;
        }

        var rateLimitingService = context.HttpContext.RequestServices.GetService<IRateLimitingService>();
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<AuthRateLimitAttribute>>();
        var structuredLogging = context.HttpContext.RequestServices.GetService<IStructuredLoggingService>();

        if (rateLimitingService == null)
        {
            // Fail-open: no limiter configured means allow, don't block auth.
            logger.LogWarning("Rate limiting service not available for {Policy} - allowing request", _policyName);
            await next();
            return;
        }

        var ipAddress = GetClientIpAddress(context.HttpContext);
        var rateLimitKey = BuildRateLimitKey(context, ipAddress);

        var rule = new RateLimitRule
        {
            Name = _policyName,
            Limit = _limit,
            Window = TimeSpan.FromMinutes(_windowMinutes),
            Type = RateLimitType.SlidingWindow,
            Scope = RateLimitScope.IpAddress,
            Action = RateLimitAction.Block,
            Priority = 100 // High priority for auth endpoints
        };

        try
        {
            var ct = context.HttpContext.RequestAborted;
            var result = await rateLimitingService.CheckRateLimitAsync(rateLimitKey, rule, ct);

            if (!result.IsAllowed)
            {
                var correlationId = structuredLogging?.GetCurrentCorrelationId();

                structuredLogging?.LogSecurityEvent(
                    "AuthRateLimitExceeded",
                    "anonymous",
                    ipAddress,
                    context.HttpContext.Request.Headers.UserAgent.FirstOrDefault() ?? "unknown",
                    false,
                    $"Policy: {_policyName}, Endpoint: {context.HttpContext.Request.Path}, Limit: {_limit}/{_windowMinutes}min",
                    correlationId);

                logger.LogWarning(
                    "Rate limit exceeded for {Policy} from IP {IpAddress}. Limit: {Limit}/{Window}min. Reset: {ResetTime}",
                    _policyName, ipAddress, _limit, _windowMinutes, result.ResetTime);

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers["X-RateLimit-Limit"] = _limit.ToString();
                context.HttpContext.Response.Headers["X-RateLimit-Remaining"] = result.Remaining.ToString();
                context.HttpContext.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString();
                context.HttpContext.Response.Headers["X-RateLimit-Policy"] = _policyName;

                var retryAfterSeconds = (int)(result.ResetTime - DateTime.UtcNow).TotalSeconds;
                if (retryAfterSeconds > 0)
                {
                    context.HttpContext.Response.Headers["Retry-After"] = retryAfterSeconds.ToString();
                }

                context.Result = new ObjectResult(new
                {
                    success = false,
                    message = "Too many requests. Please try again later.",
                    errorCode = "RATE_LIMIT_EXCEEDED",
                    retryAfterSeconds = retryAfterSeconds > 0 ? retryAfterSeconds : (int)TimeSpan.FromMinutes(_windowMinutes).TotalSeconds,
                    policy = _policyName
                })
                {
                    StatusCode = StatusCodes.Status429TooManyRequests
                };

                return;
            }

            await rateLimitingService.RecordRequestAsync(rateLimitKey, rule, ct);

            context.HttpContext.Response.OnStarting(() =>
            {
                if (!context.HttpContext.Response.Headers.ContainsKey("X-RateLimit-Limit"))
                {
                    context.HttpContext.Response.Headers["X-RateLimit-Limit"] = _limit.ToString();
                    context.HttpContext.Response.Headers["X-RateLimit-Remaining"] = Math.Max(0, result.Remaining - 1).ToString();
                    context.HttpContext.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString();
                    context.HttpContext.Response.Headers["X-RateLimit-Policy"] = _policyName;
                }
                return Task.CompletedTask;
            });

            await next();
        }
        catch (Exception ex)
        {
            // Fail-open: a rate-limiter outage must not cascade into an auth outage.
            logger.LogError(ex, "Rate limiting check failed for {Policy} - allowing request", _policyName);
            await next();
        }
    }

    private string BuildRateLimitKey(ActionExecutingContext context, string ipAddress)
    {
        var baseKey = $"auth:{_policyName}:ip:{ipAddress}";

        if (_useEmailKey)
        {
            var email = ExtractEmailFromRequest(context);
            if (!string.IsNullOrEmpty(email))
            {
                email = email.ToLowerInvariant().Trim();
                return $"{baseKey}:email:{email}";
            }
        }

        return baseKey;
    }

    private string? ExtractEmailFromRequest(ActionExecutingContext context)
    {
        foreach (var arg in context.ActionArguments)
        {
            if (arg.Value == null) continue;

            var emailProperty = arg.Value.GetType().GetProperty("Email");
            if (emailProperty != null)
            {
                var emailValue = emailProperty.GetValue(arg.Value) as string;
                if (!string.IsNullOrEmpty(emailValue))
                {
                    return emailValue;
                }
            }
        }

        return null;
    }

    private static string GetClientIpAddress(HttpContext context)
    {
        // Cloudflare Tunnel always sets CF-Connecting-IP to the real client IP.
        // Prefer it over RemoteIpAddress because ForwardedHeaders' default known-proxy
        // list only trusts 127.0.0.1 — the cloudflared sidecar sits on a Docker bridge
        // (172.x.x.x) and is silently untrusted, collapsing every public request onto
        // a single shared IP bucket.
        var cf = context.Request.Headers["CF-Connecting-IP"].ToString();
        if (!string.IsNullOrWhiteSpace(cf))
        {
            return cf.Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

/// <summary>
/// Pre-configured rate limit for login attempts.
/// Production: 5 attempts per 15 minutes per IP to prevent brute force attacks.
/// Development: 100 attempts per 15 minutes (localhost restarts burn attempts fast).
/// </summary>
public class LoginRateLimitAttribute : AuthRateLimitAttribute
{
    public LoginRateLimitAttribute()
        : base(limit: 5, windowMinutes: 15, policyName: "login", useEmailKey: false)
    {
    }

    /// <summary>
    /// Override to use generous limits in Development so app restarts don't
    /// lock developers out of their own login page.
    /// </summary>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var env = context.HttpContext.RequestServices.GetService<IWebHostEnvironment>();
        if (env?.IsDevelopment() == true)
        {
            var rateLimitingService = context.HttpContext.RequestServices.GetService<IRateLimitingService>();
            if (rateLimitingService != null)
            {
                var ipAddress = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var key = $"auth:login:ip:{ipAddress}";
                var devRule = new RateLimitRule
                {
                    Name = "login",
                    Limit = 100,
                    Window = TimeSpan.FromMinutes(15),
                    Type = RateLimitType.SlidingWindow,
                    Scope = RateLimitScope.IpAddress,
                    Action = RateLimitAction.Block,
                    Priority = 100
                };
                var ct = context.HttpContext.RequestAborted;
                var result = await rateLimitingService.CheckRateLimitAsync(key, devRule, ct);
                if (result.IsAllowed)
                {
                    await rateLimitingService.RecordRequestAsync(key, devRule, ct);
                    await next();
                    return;
                }
            }
            else
            {
                await next();
                return;
            }
        }
        await base.OnActionExecutionAsync(context, next);
    }
}

/// <summary>
/// Pre-configured rate limit for registration attempts.
/// 3 attempts per hour per IP to prevent mass account creation.
/// </summary>
public class RegisterRateLimitAttribute : AuthRateLimitAttribute
{
    public RegisterRateLimitAttribute()
        : base(limit: 3, windowMinutes: 60, policyName: "register", useEmailKey: false)
    {
    }
}

/// <summary>
/// Pre-configured rate limit for password reset attempts.
/// 3 attempts per hour per IP+email combination to prevent abuse.
/// </summary>
public class PasswordResetRateLimitAttribute : AuthRateLimitAttribute
{
    public PasswordResetRateLimitAttribute()
        : base(limit: 3, windowMinutes: 60, policyName: "password_reset", useEmailKey: true)
    {
    }
}

/// <summary>
/// Pre-configured rate limit for MFA verification attempts.
/// 5 attempts per 15 minutes per IP to prevent brute force of MFA codes.
/// </summary>
public class MfaRateLimitAttribute : AuthRateLimitAttribute
{
    public MfaRateLimitAttribute()
        : base(limit: 5, windowMinutes: 15, policyName: "mfa_verification", useEmailKey: false)
    {
    }
}

/// <summary>
/// Pre-configured rate limit for token refresh attempts.
/// Default: 10 attempts per 1 minute per IP - more generous since refresh is automated by the
/// frontend, but still capped to prevent token grinding attacks.
///
/// Configurable via:
///   RateLimiting:RefreshToken:PermitLimit     (int, default 10)
///   RateLimiting:RefreshToken:WindowMinutes   (int, default 1)
///
/// E2E env raises the cap so cascade-induced refresh storms don't add 429 noise on top of
/// auth-fix runs. Production retains the default.
/// </summary>
public class RefreshTokenRateLimitAttribute : AuthRateLimitAttribute
{
    public RefreshTokenRateLimitAttribute()
        : base(limit: 10, windowMinutes: 1, policyName: "refresh_token", useEmailKey: false)
    {
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var config = context.HttpContext.RequestServices.GetService<IConfiguration>();
        if (config != null)
        {
            var limitStr = config["RateLimiting:RefreshToken:PermitLimit"];
            var windowStr = config["RateLimiting:RefreshToken:WindowMinutes"];

            if (int.TryParse(limitStr, out var configLimit) && configLimit > 0)
            {
                var window = int.TryParse(windowStr, out var configWindow) && configWindow > 0
                    ? configWindow
                    : 1;
                await ApplyOverride(context, next, configLimit, window);
                return;
            }
        }

        await base.OnActionExecutionAsync(context, next);
    }

    private static async Task ApplyOverride(
        ActionExecutingContext context,
        ActionExecutionDelegate next,
        int permitLimit,
        int windowMinutes)
    {
        var rateLimitingService = context.HttpContext.RequestServices.GetService<IRateLimitingService>();
        if (rateLimitingService == null)
        {
            await next();
            return;
        }

        var ipAddress = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var key = $"auth:refresh_token:ip:{ipAddress}";
        var rule = new RateLimitRule
        {
            Name = "refresh_token",
            Limit = permitLimit,
            Window = TimeSpan.FromMinutes(windowMinutes),
            Type = RateLimitType.SlidingWindow,
            Scope = RateLimitScope.IpAddress,
            Action = RateLimitAction.Block,
            Priority = 100
        };

        var ct = context.HttpContext.RequestAborted;
        var result = await rateLimitingService.CheckRateLimitAsync(key, rule, ct);
        if (!result.IsAllowed)
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Result = new ObjectResult(new
            {
                success = false,
                message = "Too many requests. Please try again later.",
                errorCode = "RATE_LIMIT_EXCEEDED",
                policy = "refresh_token"
            })
            {
                StatusCode = StatusCodes.Status429TooManyRequests
            };
            return;
        }

        await rateLimitingService.RecordRequestAsync(key, rule, ct);
        await next();
    }
}

/// <summary>
/// Pre-configured rate limit for email verification resend.
/// 3 attempts per hour per IP+email combination to prevent email spam.
/// </summary>
public class EmailVerificationRateLimitAttribute : AuthRateLimitAttribute
{
    public EmailVerificationRateLimitAttribute()
        : base(limit: 3, windowMinutes: 60, policyName: "email_verification", useEmailKey: true)
    {
    }
}
