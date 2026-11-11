using SailNexus.DTOs.Common;
using SailNexus.Exceptions;
using SailNexus.Infrastructure.Exceptions;
using SailNexus.Monitoring;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Global exception handling middleware for consistent error responses
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _environment;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly IServiceProvider _serviceProvider;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IWebHostEnvironment environment,
        IStructuredLoggingService structuredLogging,
        IServiceProvider serviceProvider)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
        _structuredLogging = structuredLogging;
        _serviceProvider = serviceProvider;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            var correlationId = context.TraceIdentifier;
            var stopwatch = Stopwatch.StartNew();

            // Log structured error information
            await _structuredLogging.LogErrorAsync(
                exception,
                "Unhandled exception in request pipeline",
                new Dictionary<string, object>
                {
                    ["CorrelationId"] = correlationId,
                    ["RequestPath"] = context.Request.Path.Value ?? string.Empty,
                    ["RequestMethod"] = context.Request.Method,
                    ["UserAgent"] = context.Request.Headers.UserAgent.ToString(),
                    ["RemoteIP"] = context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    ["RequestId"] = Activity.Current?.Id ?? correlationId,
                    ["UserId"] = context.User?.Identity?.Name ?? "anonymous"
                });

            await HandleExceptionAsync(context, exception, correlationId);

            stopwatch.Stop();
            _logger.LogDebug("Exception handling completed in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception, string correlationId)
    {
        // Don't modify headers if response has already started
        if (context.Response.HasStarted)
        {
            _logger.LogWarning("Cannot handle exception - response has already started");
            return;
        }

        context.Response.Clear();
        context.Response.ContentType = "application/json";

        var response = await CreateErrorResponseAsync(exception, correlationId);
        context.Response.StatusCode = response.StatusCode;

        // Add security headers
        context.Response.Headers.Remove("Server");
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["X-Request-ID"] = correlationId;

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = null,
            WriteIndented = true
        };

        var jsonResponse = JsonSerializer.Serialize(response.ApiResponse, jsonOptions);
        await context.Response.WriteAsync(jsonResponse);
    }

    private async Task<ErrorResponse> CreateErrorResponseAsync(Exception exception, string correlationId)
    {
        var isDevelopment = _environment.IsDevelopment();

        // Record error metrics
        await RecordErrorMetricsAsync(exception, correlationId);

        return exception switch
        {
            ArgumentException or ArgumentNullException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.BadRequest,
                ApiResponse = ApiResponse<object>.Fail(
                    SanitizeErrorMessage(exception.Message),
                    "INVALID_ARGUMENT",
                    CreateErrorDetails(exception, correlationId, isDevelopment))
            },

            ListingNotFoundException listingEx => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.NotFound,
                ApiResponse = ApiResponse<object>.Fail(
                    listingEx.Message,
                    "LISTING_NOT_FOUND",
                    new { listingId = listingEx.ListingId, correlationId })
            },

            UnauthorizedAccessException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.Unauthorized,
                ApiResponse = ApiResponse<object>.Fail(
                    "Access denied. Please check your authentication.",
                    "UNAUTHORIZED",
                    CreateErrorDetails(exception, correlationId, isDevelopment))
            },

            // Subscription limit exceeded - return 403 with structured data for upgrade prompts
            SubscriptionLimitException limitEx => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.Forbidden,
                ApiResponse = new ApiResponse<object>
                {
                    Success = false,
                    Message = limitEx.Message,
                    Error = new ApiError
                    {
                        Code = "subscription_limit_reached",
                        Message = limitEx.Message
                    },
                    Data = new
                    {
                        feature = limitEx.Feature,
                        currentUsage = limitEx.CurrentUsage,
                        limit = limitEx.Limit,
                        suggestedPlan = limitEx.SuggestedPlan,
                        suggestedPlanName = limitEx.SuggestedPlanName
                    }
                }
            },

            Microsoft.Data.SqlClient.SqlException sqlEx when IsTransientError(sqlEx) => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.ServiceUnavailable,
                ApiResponse = ApiResponse<object>.Fail(
                    "Database is temporarily unavailable. Please try again.",
                    "DATABASE_UNAVAILABLE",
                    CreateErrorDetails(exception, correlationId, isDevelopment))
            },

            Microsoft.Data.SqlClient.SqlException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.InternalServerError,
                ApiResponse = ApiResponse<object>.Fail(
                    "Database error occurred. Please contact support if this persists.",
                    "DATABASE_ERROR",
                    CreateErrorDetails(exception, correlationId, isDevelopment))
            },

            InvalidOperationException when exception.Message.Contains("not found") => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.NotFound,
                ApiResponse = ApiResponse<object>.Fail(
                    exception.Message,
                    "NOT_FOUND",
                    isDevelopment ? exception.StackTrace : null)
            },

            InvalidOperationException when exception.Message.Contains("already exists") ||
                                           exception.Message.Contains("already booked") ||
                                           exception.Message.Contains("duplicate") => new ErrorResponse
                                           {
                                               StatusCode = (int)HttpStatusCode.Conflict,
                                               ApiResponse = ApiResponse<object>.Fail(
                    exception.Message,
                    "RESOURCE_CONFLICT",
                    isDevelopment ? exception.StackTrace : null)
                                           },

            InvalidOperationException when exception.Message.Contains("too recently") ||
                                           exception.Message.Contains("rate limit") ||
                                           exception.Message.Contains("throttle") => new ErrorResponse
                                           {
                                               StatusCode = (int)HttpStatusCode.TooManyRequests,
                                               ApiResponse = ApiResponse<object>.Fail(
                    exception.Message,
                    "RATE_LIMITED",
                    isDevelopment ? exception.StackTrace : null)
                                           },

            InvalidOperationException when exception.Message.Contains("built-in") ||
                                           exception.Message.Contains("cannot modify") ||
                                           exception.Message.Contains("cannot delete") => new ErrorResponse
                                           {
                                               StatusCode = (int)HttpStatusCode.Forbidden,
                                               ApiResponse = ApiResponse<object>.Fail(
                    exception.Message,
                    "OPERATION_FORBIDDEN",
                    isDevelopment ? exception.StackTrace : null)
                                           },

            InvalidOperationException when exception.Message.Contains("Port") ||
                                           exception.Message.Contains("still in use") => new ErrorResponse
                                           {
                                               StatusCode = (int)HttpStatusCode.ServiceUnavailable,
                                               ApiResponse = ApiResponse<object>.Fail(
                    "Service temporarily unavailable. Please try again later.",
                    "SERVICE_UNAVAILABLE",
                    isDevelopment ? exception.StackTrace : null)
                                           },

            InvalidOperationException when exception.Message.Contains("configuration") ||
                                           exception.Message.Contains("key not configured") ||
                                           exception.Message.Contains("JWT") => new ErrorResponse
                                           {
                                               StatusCode = (int)HttpStatusCode.InternalServerError,
                                               ApiResponse = ApiResponse<object>.Fail(
                    "Service configuration error. Please contact support.",
                    "CONFIGURATION_ERROR",
                    isDevelopment ? exception.StackTrace : null)
                                           },

            // General InvalidOperationException (catch-all for any other cases)
            InvalidOperationException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.BadRequest,
                ApiResponse = ApiResponse<object>.Fail(
                    exception.Message,
                    "INVALID_OPERATION",
                    isDevelopment ? exception.StackTrace : null)
            },

            TimeoutException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.RequestTimeout,
                ApiResponse = ApiResponse<object>.Fail(
                    "The request timed out. Please try again.",
                    "REQUEST_TIMEOUT",
                    isDevelopment ? exception.StackTrace : null)
            },

            HttpRequestException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.BadGateway,
                ApiResponse = ApiResponse<object>.Fail(
                    "External service error. Please try again later.",
                    "EXTERNAL_SERVICE_ERROR",
                    isDevelopment ? exception.StackTrace : null)
            },

            TaskCanceledException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.RequestTimeout,
                ApiResponse = ApiResponse<object>.Fail(
                    "The request was cancelled or timed out.",
                    "REQUEST_CANCELLED",
                    isDevelopment ? exception.StackTrace : null)
            },

            // Database-related exceptions (more specific first)
            Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.Conflict,
                ApiResponse = ApiResponse<object>.Fail(
                    "The record was modified by another user. Please refresh and try again.",
                    "CONCURRENCY_CONFLICT",
                    isDevelopment ? exception.StackTrace : null)
            },

            Microsoft.EntityFrameworkCore.DbUpdateException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.Conflict,
                ApiResponse = ApiResponse<object>.Fail(
                    "Database operation failed. This may be due to a constraint violation.",
                    "DATABASE_CONFLICT",
                    isDevelopment ? exception.StackTrace : null)
            },

            // JSON and serialization errors
            JsonException => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.BadRequest,
                ApiResponse = ApiResponse<object>.Fail(
                    "Invalid JSON format in request.",
                    "INVALID_JSON",
                    isDevelopment ? exception.StackTrace : null)
            },

            // Default case for all other exceptions
            _ => new ErrorResponse
            {
                StatusCode = (int)HttpStatusCode.InternalServerError,
                ApiResponse = ApiResponse<object>.Fail(
                    isDevelopment ? SanitizeErrorMessage(exception.Message) : "An internal server error occurred. Please contact support if this issue persists.",
                    "INTERNAL_SERVER_ERROR",
                    CreateErrorDetails(exception, correlationId, isDevelopment))
            }
        };
    }

    private async Task RecordErrorMetricsAsync(Exception exception, string correlationId)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var metricsService = scope.ServiceProvider.GetService<IMetricsService>();

            if (metricsService != null)
            {
                await metricsService.IncrementCounterAsync("unhandled_exceptions_total", new Dictionary<string, string>
                {
                    ["exception_type"] = exception.GetType().Name,
                    ["correlation_id"] = correlationId
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record error metrics for correlation ID: {CorrelationId}", correlationId);
        }
    }

    private static string SanitizeErrorMessage(string message)
    {
        // Remove sensitive information from error messages
        if (string.IsNullOrWhiteSpace(message))
            return "An error occurred.";

        // Remove potential sensitive data patterns
        var sensitivePatterns = new[]
        {
            @"password[\s]*[:=][\s]*[^\s]+",
            @"token[\s]*[:=][\s]*[^\s]+",
            @"key[\s]*[:=][\s]*[^\s]+",
            @"secret[\s]*[:=][\s]*[^\s]+",
            @"connectionstring[\s]*[:=][\s]*[^\s]+"
        };

        foreach (var pattern in sensitivePatterns)
        {
            message = System.Text.RegularExpressions.Regex.Replace(message, pattern, "[REDACTED]",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        return message.Length > 500 ? message[..500] + "..." : message;
    }

    private static bool IsTransientError(Microsoft.Data.SqlClient.SqlException sqlException)
    {
        // Common transient SQL error codes
        var transientErrorCodes = new[] { 2, 53, 121, 233, 997, 1205, 1222, 8645, 8651, 20 };
        return transientErrorCodes.Contains(sqlException.Number);
    }

    private static object? CreateErrorDetails(Exception exception, string correlationId, bool isDevelopment)
    {
        if (!isDevelopment)
        {
            return new
            {
                CorrelationId = correlationId,
                Timestamp = DateTime.UtcNow.ToString("O"),
                Message = "For technical details, contact support with the correlation ID."
            };
        }

        return new
        {
            CorrelationId = correlationId,
            Message = SanitizeErrorMessage(exception.Message),
            Type = exception.GetType().FullName,
            StackTrace = exception.StackTrace,
            InnerException = exception.InnerException != null ? SanitizeErrorMessage(exception.InnerException.Message) : null,
            Data = exception.Data.Count > 0 ? exception.Data : null,
            Source = exception.Source,
            Timestamp = DateTime.UtcNow.ToString("O")
        };
    }

    private class ErrorResponse
    {
        public int StatusCode { get; set; }
        public ApiResponse<object> ApiResponse { get; set; } = null!;
    }
}
