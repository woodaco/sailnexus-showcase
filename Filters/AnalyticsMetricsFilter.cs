using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Prometheus;
using SailNexus.Monitoring;

namespace SailNexus.Filters;

/// <summary>
/// Wraps every analytics controller action with Prometheus timing and a
/// request-count increment. Applied via <see cref="AnalyticsMetricsAttribute"/>.
/// The endpoint label is "<c>{Controller}.{Action}</c>"; the status label is
/// the HTTP status family (<c>2xx</c>/<c>4xx</c>/<c>5xx</c>) — low-cardinality
/// so Prometheus stays small.
/// </summary>
public sealed class AnalyticsMetricsFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var endpoint = context.ActionDescriptor is ControllerActionDescriptor cad
            ? $"{cad.ControllerName}.{cad.ActionName}"
            : context.ActionDescriptor.DisplayName ?? "unknown";

        using (AnalyticsMetrics.QueryDurationSeconds.WithLabels(endpoint).NewTimer())
        {
            var executed = await next();

            int statusCode = executed.Exception != null
                ? 500
                : context.HttpContext.Response.StatusCode;

            var statusFamily = statusCode switch
            {
                >= 200 and < 300 => "2xx",
                >= 300 and < 400 => "3xx",
                >= 400 and < 500 => "4xx",
                _ => "5xx"
            };

            AnalyticsMetrics.RequestsTotal.WithLabels(endpoint, statusFamily).Inc();
        }
    }
}

/// <summary>
/// Attribute marker that attaches <see cref="AnalyticsMetricsFilter"/> to a
/// controller (or action). Registered via <c>ServiceFilter</c> so DI-activated
/// dependencies (none today, but future-proof) work.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class AnalyticsMetricsAttribute : Microsoft.AspNetCore.Mvc.ServiceFilterAttribute
{
    public AnalyticsMetricsAttribute() : base(typeof(AnalyticsMetricsFilter)) { }
}
