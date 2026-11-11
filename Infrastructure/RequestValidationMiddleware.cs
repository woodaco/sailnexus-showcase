using Microsoft.Extensions.Options;
using SailNexus.DTOs.Common;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class RequestValidationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestValidationMiddleware> _logger;
    private readonly RateLimitingSettings _rateLimitingSettings;

    public RequestValidationMiddleware(RequestDelegate next, ILogger<RequestValidationMiddleware> logger, IOptions<RateLimitingSettings> rateLimitingSettings)
    {
        _next = next;
        _logger = logger;
        _rateLimitingSettings = rateLimitingSettings.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Validate request size
        if (context.Request.ContentLength > 10 * 1024 * 1024) // 10MB limit
        {
            await WriteErrorResponse(context, 413, "Request too large", "REQUEST_TOO_LARGE");
            return;
        }

        // Validate content type for POST/PUT requests
        if (IsJsonRequest(context) && !IsValidContentType(context))
        {
            await WriteErrorResponse(context, 415, "Unsupported media type. Expected application/json", "UNSUPPORTED_MEDIA_TYPE");
            return;
        }

        // Log suspicious requests
        await LogSuspiciousActivity(context);

        // Rate limiting
        if (await IsRateLimited(context))
        {
            await WriteErrorResponse(context, 429, "Too many requests. Please slow down.", "RATE_LIMITED");
            return;
        }

        await _next(context);
    }

    private static bool IsJsonRequest(HttpContext context)
    {
        return context.Request.Method == "POST" || context.Request.Method == "PUT" || context.Request.Method == "PATCH";
    }

    private static bool IsValidContentType(HttpContext context)
    {
        var contentType = context.Request.ContentType;
        if (string.IsNullOrEmpty(contentType))
            return context.Request.ContentLength == 0;

        return contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase) ||
               contentType.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase);
    }

    private async Task LogSuspiciousActivity(HttpContext context)
    {
        // Log only clear XSS attempts and directory traversal - SQL injection is handled by Entity Framework
        var queryString = context.Request.QueryString.ToString();
        var path = context.Request.Path.ToString();

        // Focus on XSS and path traversal only - EF handles SQL injection
        var suspiciousPatterns = new[]
        {
            "<script", "javascript:", "eval(", "alert(", "onclick=", "onerror=",
            "../", "..\\", "%2e%2e", "%252e%252e", "../../", "%2e%2e%2f", "%2e%2e%5c"
        };

        var requestContent = queryString + " " + path;
        foreach (var pattern in suspiciousPatterns)
        {
            if (requestContent.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                var userAgent = context.Request.Headers["User-Agent"].ToString();
                var referer = context.Request.Headers["Referer"].ToString();
                _logger.LogWarning("Suspicious request detected: {Method} {Path} from {IP} - User-Agent: {UserAgent} - Referer: {Referer} - Pattern: {Pattern}",
                    context.Request.Method,
                    context.Request.Path,
                    context.Connection.RemoteIpAddress,
                    userAgent,
                    referer,
                    pattern);
                break;
            }
        }

        await Task.CompletedTask;
    }

    private async Task<bool> IsRateLimited(HttpContext context)
    {
        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var cacheKey = $"RateLimit_{clientIp}";

        // Get cache service from request scope
        var cacheService = context.RequestServices.GetRequiredService<ICacheService>();

        var entry = await cacheService.GetOrSetAsync(cacheKey,
            () => Task.FromResult(new RateLimitEntry { Count = 0, FirstRequestTime = DateTimeOffset.UtcNow }),
            TimeSpan.FromSeconds(_rateLimitingSettings.WindowSeconds));

        entry.Count++;

        if (entry.Count > _rateLimitingSettings.MaxRequests)
        {
            context.Response.Headers["Retry-After"] = _rateLimitingSettings.WindowSeconds.ToString();
            return true;
        }

        return false;
    }

    private static async Task WriteErrorResponse(HttpContext context, int statusCode, string message, string errorCode)
    {
        // Don't write response if it has already started
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var errorResponse = ApiResponse<object>.Fail(message, errorCode);

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = null,
            WriteIndented = true
        };

        var jsonResponse = JsonSerializer.Serialize(errorResponse, jsonOptions);
        await context.Response.WriteAsync(jsonResponse);
    }
}

public class RateLimitEntry
{
    public int Count { get; set; }
    public DateTimeOffset FirstRequestTime { get; set; }
}
