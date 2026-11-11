using Microsoft.AspNetCore.Http;
using SailNexus.Services.Audit;
using System.Text.Json;

namespace SailNexus.Middleware
{
    public class AuditTrailMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<AuditTrailMiddleware> _logger;

        public AuditTrailMiddleware(RequestDelegate next, ILogger<AuditTrailMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, IAuditTrailService auditService)
        {
            var startTime = DateTime.UtcNow;

            await _next(context);

            var duration = DateTime.UtcNow - startTime;

            if (ShouldAuditRequest(context))
            {
                try
                {
                    await LogRequestAsync(context, auditService, duration);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in audit trail middleware");
                }
            }
        }

        private bool ShouldAuditRequest(HttpContext context)
        {
            var path = context.Request.Path.Value?.ToLower() ?? "";
            var method = context.Request.Method.ToUpper();

            // Don't audit health checks, static files, or frequent polling endpoints
            if (path.Contains("/health") ||
                path.Contains("/swagger") ||
                path.Contains("/hub") || // SignalR
                path.Contains("/_vs/") ||
                path.Contains("/css/") ||
                path.Contains("/js/") ||
                path.Contains("/images/"))
            {
                return false;
            }

            if (HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsDelete(method) || HttpMethods.IsPatch(method))
            {
                return true;
            }

            if (HttpMethods.IsGet(method) && (
                path.Contains("/admin/") ||
                path.Contains("/api/users/") ||
                path.Contains("/api/auth/") ||
                path.Contains("/api/scrapers/") ||
                path.Contains("/export")))
            {
                return true;
            }

            return false;
        }

        private async Task LogRequestAsync(HttpContext context, IAuditTrailService auditService, TimeSpan duration)
        {
            try
            {
                var user = context.User?.Identity?.Name;
                var userId = context.User?.FindFirst("sub")?.Value ??
                           context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                var action = $"{context.Request.Method} {context.Request.Path}";
                var details = JsonSerializer.Serialize(new
                {
                    Method = context.Request.Method,
                    Path = context.Request.Path.Value,
                    QueryString = context.Request.QueryString.Value,
                    StatusCode = context.Response.StatusCode,
                    Duration = duration.TotalMilliseconds,
                    UserAgent = context.Request.Headers["User-Agent"].FirstOrDefault(),
                    Referer = context.Request.Headers["Referer"].FirstOrDefault()
                });

                var entityType = DetermineEntityType(context.Request.Path.Value ?? "");
                var entityId = ExtractEntityId(context.Request.Path.Value ?? "");

                await auditService.LogActionAsync(action, entityType, entityId, userId, null, null, details);

                if (context.Request.Path.Value?.Contains("/auth/") == true)
                {
                    var eventType = context.Request.Path.Value.Contains("/login") ? "LOGIN_ATTEMPT" :
                                   context.Request.Path.Value.Contains("/logout") ? "LOGOUT" :
                                   context.Request.Path.Value.Contains("/register") ? "REGISTRATION_ATTEMPT" :
                                   "AUTH_ACTION";

                    // Auth endpoints now return proper HTTP status codes:
                    // 401 for invalid credentials, 403 for locked/forbidden, 200 for success
                    var success = context.Response.StatusCode < 400;
                    await auditService.LogSecurityEventAsync(
                        success ? eventType + "_SUCCESS" : eventType + "_FAILED",
                        userId,
                        context.Connection.RemoteIpAddress?.ToString(),
                        $"Status: {context.Response.StatusCode}, Duration: {duration.TotalMilliseconds}ms");
                }

                if (context.Request.Path.Value?.Contains("/admin/") == true)
                {
                    await auditService.LogSecurityEventAsync("ADMIN_ACTION",
                        userId,
                        context.Connection.RemoteIpAddress?.ToString(),
                        $"Admin action: {action}, Status: {context.Response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to log audit trail for request {Path}", context.Request.Path);
            }
        }

        private string DetermineEntityType(string path)
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length >= 2 && segments[0].Equals("api", StringComparison.OrdinalIgnoreCase))
            {
                return segments[1] switch
                {
                    "listings" => "SailboatListing",
                    "users" => "User",
                    "alerts" => "PriceAlert",
                    "favorites" => "UserFavorite",
                    "searches" => "SavedSearch",
                    "scrapers" => "ScraperConfiguration",
                    "auth" => "Authentication",
                    "admin" => "Administration",
                    _ => "Unknown"
                };
            }

            return path.Contains("/admin/") ? "Administration" : "Web";
        }

        private int? ExtractEntityId(string path)
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

            foreach (var segment in segments)
            {
                if (int.TryParse(segment, out var id))
                {
                    return id;
                }
            }

            return null;
        }
    }

    public static class AuditTrailMiddlewareExtensions
    {
        public static IApplicationBuilder UseAuditTrail(this IApplicationBuilder builder)
        {
            return builder.UseMiddleware<AuditTrailMiddleware>();
        }
    }
}