using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.Infrastructure;
using System.Diagnostics;

namespace SailNexus.Filters;

public class StructuredLoggingActionFilter : IAsyncActionFilter
{
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly ILogger<StructuredLoggingActionFilter> _logger;

    public StructuredLoggingActionFilter(
        IStructuredLoggingService structuredLogging,
        ILogger<StructuredLoggingActionFilter> logger)
    {
        _structuredLogging = structuredLogging;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var stopwatch = Stopwatch.StartNew();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation(
                "ActionStart",
                "Controller",
                LogLevel.Debug,
                $"Starting {context.ActionDescriptor.DisplayName}",
                correlationId: correlationId);

            var result = await next();

            stopwatch.Stop();

            _structuredLogging.LogApiRequest(
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path,
                context.HttpContext.Response.StatusCode,
                stopwatch.Elapsed.TotalMilliseconds,
                correlationId);

            if (result.Exception != null)
            {
                _structuredLogging.LogError(
                    result.Exception,
                    "ActionExecution",
                    "Controller",
                    $"Action: {context.ActionDescriptor.DisplayName}",
                    correlationId);
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            _structuredLogging.LogError(
                ex,
                "ActionExecution",
                "Controller",
                $"Action: {context.ActionDescriptor.DisplayName}",
                correlationId);

            _structuredLogging.LogApiRequest(
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path,
                500,
                stopwatch.Elapsed.TotalMilliseconds,
                correlationId);

            throw;
        }
    }
}