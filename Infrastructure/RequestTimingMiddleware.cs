using SailNexus.Infrastructure.Boot;

namespace SailNexus.Infrastructure;

/// <summary>
/// Middleware to track request timing for API response metadata.
///
/// Two modes:
///   - <b>Steady-state</b>: requests over <c>SlowThresholdMs</c> (default
///     1000ms) log a WRN. The signal is "production endpoint suddenly
///     got slow."
///   - <b>Cold-boot grace</b>: while the
///     <see cref="BootGraceKeys.Default"/> window is still open (or any
///     core boot signal is still pending), the threshold is raised to
///     <c>BootSlowThresholdMs</c> (default 5000ms) and the log is
///     downgraded to INF. During cold boot every dependency is warming
///     and the first 5 minutes of requests are routinely 1-3s slow —
///     flagging them as WRN wasted the operator's attention.
/// </summary>
public class RequestTimingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTimingMiddleware> _logger;
    private readonly IBootGate _bootGate;

    // Thresholds intentionally hardcoded as static defaults — they are
    // observability heuristics, not load-bearing config knobs. If you
    // need to tune them at runtime, promote to options.
    private const double SlowThresholdMs = 1000;
    private const double BootSlowThresholdMs = 5000;

    // SignalR hub paths are long-lived WebSocket connections, not slow HTTP requests.
    // Health check endpoints probe external services with inherent latency and should
    // not trigger slow-request warnings.
    private static readonly HashSet<string> _excludedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/scraperHub",
        "/notificationHub",
        "/priceUpdateHub",
        "/schedulingHub",
        "/recommendationHub",
        "/semanticIntelligenceHub",
        "/llmActivityHub",
        "/api/health"
    };

    public RequestTimingMiddleware(
        RequestDelegate next,
        ILogger<RequestTimingMiddleware> logger,
        IBootGate bootGate)
    {
        _next = next;
        _logger = logger;
        _bootGate = bootGate;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var startTime = DateTime.UtcNow;
        context.Items["RequestStartTime"] = startTime;

        try
        {
            await _next(context);
        }
        finally
        {
            var endTime = DateTime.UtcNow;
            var duration = endTime - startTime;

            var path = context.Request.Path.Value ?? "";
            var isWebSocketUpgrade = context.WebSockets.IsWebSocketRequest
                || string.Equals(context.Request.Headers.Upgrade, "websocket", StringComparison.OrdinalIgnoreCase);
            var isExcludedPath = _excludedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            if (!isWebSocketUpgrade && !isExcludedPath)
            {
                var ms = duration.TotalMilliseconds;
                // Boot phase: cold/warming → relax threshold + downgrade to INF
                var bootPhase = _bootGate.Phase;
                if (bootPhase != BootPhase.Ready)
                {
                    if (ms > BootSlowThresholdMs)
                    {
                        _logger.LogInformation(
                            "Slow request during {Phase} phase: {Method} {Path} took {Duration}ms (threshold {Threshold}ms)",
                            bootPhase, context.Request.Method, context.Request.Path, ms, BootSlowThresholdMs);
                    }
                }
                else if (ms > SlowThresholdMs)
                {
                    _logger.LogWarning("Slow request: {Method} {Path} took {Duration}ms",
                        context.Request.Method, context.Request.Path, ms);
                }
            }

            // Add timing headers for debugging (only if response hasn't started)
            if (!context.Response.HasStarted)
            {
                context.Response.Headers.TryAdd("X-Response-Time", $"{duration.TotalMilliseconds}ms");
                context.Response.Headers.TryAdd("X-Request-ID", context.TraceIdentifier);
            }
        }
    }
}
