using SailNexus.Constants;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    private readonly IConfiguration _configuration;
    private readonly bool _isDisabled;

    public RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger, IConfiguration configuration, IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _configuration = configuration;
        // Compute once at startup. Disabled when:
        //   - config says RateLimiting:EnableRateLimiting=false (explicit opt-out), OR
        //   - we're running under any test environment (Testing or E2E —
        //     see HostEnvironmentExtensions for the canonical list).
        // Production rules (5 logins / 15 min / IP, etc.) are untouched.
        var configValue = configuration["RateLimiting:EnableRateLimiting"];
        _isDisabled = string.Equals(configValue, "false", StringComparison.OrdinalIgnoreCase)
                   || environment.IsAnyTestEnvironment();
    }

    public async Task InvokeAsync(HttpContext context, IRateLimitingService rateLimitingService, IStructuredLoggingService structuredLogging)
    {
        // Skip rate limiting entirely if disabled via configuration or Testing environment
        if (_isDisabled)
        {
            await _next(context);
            return;
        }

        // Skip rate limiting for certain paths
        if (ShouldSkipRateLimit(context.Request.Path))
        {
            await _next(context);
            return;
        }

        var correlationId = structuredLogging.GetCurrentCorrelationId();
        var endpoint = context.Request.Path.Value ?? "/";
        var method = context.Request.Method;
        var ipAddress = GetClientIpAddress(context);
        var userId = GetUserId(context);
        var apiKey = GetApiKey(context);

        try
        {
            // Check multiple rate limit scopes
            var rateLimitTasks = new List<Task<RateLimitResult>>();

            // Check IP-based rate limiting
            rateLimitTasks.Add(rateLimitingService.CheckIpRateLimitAsync(ipAddress, endpoint));

            // Check user-based rate limiting if authenticated
            if (!string.IsNullOrEmpty(userId))
            {
                rateLimitTasks.Add(rateLimitingService.CheckUserRateLimitAsync(userId, endpoint));
            }

            // Check API key-based rate limiting
            if (!string.IsNullOrEmpty(apiKey))
            {
                rateLimitTasks.Add(rateLimitingService.CheckApiKeyRateLimitAsync(apiKey, endpoint));
            }

            // Check global rate limiting
            rateLimitTasks.Add(rateLimitingService.CheckGlobalRateLimitAsync(endpoint));

            var rateLimitResults = await Task.WhenAll(rateLimitTasks);

            // Find the most restrictive result
            var blockingResult = rateLimitResults.FirstOrDefault(r => !r.IsAllowed);

            if (blockingResult != null)
            {
                await HandleRateLimitExceeded(context, blockingResult, structuredLogging, correlationId);
                return;
            }

            // Find the most restrictive allowed result for headers
            var mostRestrictiveResult = rateLimitResults
                .Where(r => r.IsAllowed)
                .OrderBy(r => r.Remaining)
                .FirstOrDefault();

            if (mostRestrictiveResult != null)
            {
                // Add rate limit headers
                AddRateLimitHeaders(context, mostRestrictiveResult);
            }

            // Continue to next middleware
            await _next(context);

            // Record successful requests
            foreach (var result in rateLimitResults.Where(r => r.IsAllowed))
            {
                var rule = CreateRuleFromResult(result);
                var key = GetKeyForScope(result.RuleName, userId, ipAddress, apiKey, endpoint);
                await rateLimitingService.RecordRequestAsync(key, rule);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in rate limiting middleware");
            structuredLogging.LogError(ex, "RateLimitingMiddleware", "RateLimitingMiddleware",
                "Rate limiting middleware error", correlationId);

            // Continue on error (fail open)
            await _next(context);
        }
    }

    private async Task HandleRateLimitExceeded(HttpContext context, RateLimitResult result,
        IStructuredLoggingService structuredLogging, string? correlationId)
    {
        var ipAddress = GetClientIpAddress(context);
        var userId = GetUserId(context);
        var endpoint = context.Request.Path.Value ?? "/";

        // Log rate limit exceeded
        structuredLogging.LogSecurityEvent("RateLimitExceeded", userId ?? "anonymous", ipAddress,
            context.Request.Headers["User-Agent"].FirstOrDefault() ?? "unknown", false,
            $"Rule: {result.RuleName}, Endpoint: {endpoint}", correlationId);

        // Set response headers
        context.Response.StatusCode = 429; // Too Many Requests
        context.Response.Headers["X-RateLimit-Limit"] = result.Limit.ToString();
        context.Response.Headers["X-RateLimit-Remaining"] = result.Remaining.ToString();
        context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString();

        if (result.RetryAfter != TimeSpan.Zero)
        {
            context.Response.Headers["Retry-After"] = ((int)result.RetryAfter.TotalSeconds).ToString();
        }

        // Return JSON error response
        var errorResponse = new
        {
            error = "Rate limit exceeded",
            message = result.Reason,
            rule = result.RuleName,
            limit = result.Limit,
            remaining = result.Remaining,
            resetTime = result.ResetTime,
            retryAfter = (int)result.RetryAfter.TotalSeconds
        };

        var json = JsonSerializer.Serialize(errorResponse);
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(json);
    }

    private void AddRateLimitHeaders(HttpContext context, RateLimitResult result)
    {
        if (!context.Response.HasStarted)
        {
            context.Response.Headers["X-RateLimit-Limit"] = result.Limit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = result.Remaining.ToString();
            context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString();
            context.Response.Headers["X-RateLimit-Policy"] = result.RuleName;
        }
    }

    private bool ShouldSkipRateLimit(string path)
    {
        var skipPaths = _configuration.GetSection(ConfigurationKeys.RateLimitingSkipPaths).Get<string[]>() ?? Array.Empty<string>();

        var defaultSkipPaths = new[]
        {
            "/health",
            "/metrics",
            "/hangfire",
            "/scraperHub",
            "/notificationHub",
            "/priceUpdateHub",
            "/recommendationHub",
            "/schedulingHub",
            "/semanticIntelligenceHub",
            "/llmActivityHub",
            "/favicon.ico",
            "/_framework"
        };

        var allSkipPaths = skipPaths.Concat(defaultSkipPaths).ToArray();

        return allSkipPaths.Any(skipPath => path.StartsWith(skipPath, StringComparison.OrdinalIgnoreCase));
    }

    private string GetClientIpAddress(HttpContext context)
    {
        // ForwardedHeaders middleware (configured in Program.cs) already processes
        // X-Forwarded-For and updates RemoteIpAddress with the real client IP.
        // No need to manually parse proxy headers here.
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private string GetUserId(HttpContext context)
    {
        return context.User?.Identity?.Name ??
               context.User?.FindFirst("sub")?.Value ??
               context.User?.FindFirst("id")?.Value ??
               "";
    }

    private string GetApiKey(HttpContext context)
    {
        // Try Authorization header - extract user ID from JWT claims instead of using raw token
        var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
        {
            // Use the sub claim (user ID) as the rate limit key instead of the raw JWT token.
            // Using the raw token would allow rate limit bypass via token refresh.
            var subClaim = context.User?.FindFirst("sub")?.Value
                        ?? context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(subClaim))
            {
                return subClaim;
            }
            // Fallback to a hash of the token if claims aren't available yet
            return "bearer-user";
        }

        // Try X-API-Key header
        return context.Request.Headers["X-API-Key"].FirstOrDefault() ?? "";
    }

    private RateLimitRule CreateRuleFromResult(RateLimitResult result)
    {
        return new RateLimitRule
        {
            Name = result.RuleName,
            Limit = result.Limit,
            Window = result.ResetTime - DateTime.UtcNow,
            Action = result.Action
        };
    }

    private string GetKeyForScope(string ruleName, string? userId, string ipAddress, string? apiKey, string endpoint)
    {
        return ruleName.ToLower() switch
        {
            var name when name.Contains("user") => $"user:{userId}:{endpoint}",
            var name when name.Contains("ip") => $"ip:{ipAddress}:{endpoint}",
            var name when name.Contains("apikey") => $"apikey:{apiKey}:{endpoint}",
            var name when name.Contains("global") => $"global:{endpoint}",
            _ => $"custom:{ruleName}:{endpoint}"
        };
    }
}
