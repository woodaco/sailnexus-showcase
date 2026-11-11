using System.Net;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Middleware to handle authentication and authorization errors consistently
/// </summary>
public class AuthenticationErrorMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuthenticationErrorMiddleware> _logger;

    public AuthenticationErrorMiddleware(RequestDelegate next, ILogger<AuthenticationErrorMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception in authentication middleware");
            throw; // Let other middleware handle general exceptions
        }

        // Handle authentication/authorization response codes after the request
        if (context.Response.StatusCode == (int)HttpStatusCode.Unauthorized ||
            context.Response.StatusCode == (int)HttpStatusCode.Forbidden)
        {
            await HandleAuthenticationErrorAsync(context);
        }
    }

    private async Task HandleAuthenticationErrorAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        var method = context.Request.Method;
        var statusCode = context.Response.StatusCode;

        // Don't modify response if it's already started
        if (context.Response.HasStarted)
            return;

        var errorMessage = statusCode switch
        {
            401 => "Authentication required. Please provide a valid JWT token.",
            403 => "Access denied. You don't have permission to access this resource.",
            _ => "Access denied"
        };

        _logger.LogWarning("Authentication/Authorization error: {StatusCode} for {Method} {Path}",
            statusCode, method, path);

        // Clear any existing content
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var errorResponse = new
        {
            error = statusCode == 401 ? "Unauthorized" : "Forbidden",
            message = errorMessage,
            statusCode = statusCode,
            path = path,
            timestamp = DateTime.UtcNow,
            correlationId = context.TraceIdentifier
        };

        var jsonResponse = JsonSerializer.Serialize(errorResponse);
        await context.Response.WriteAsync(jsonResponse);
    }
}

/// <summary>
/// Extension method for registering authentication error middleware
/// </summary>
public static class AuthenticationErrorMiddlewareExtensions
{
    public static IApplicationBuilder UseAuthenticationErrorHandling(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<AuthenticationErrorMiddleware>();
    }
}
