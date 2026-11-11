using System.Diagnostics;

namespace SailNexus.Infrastructure;

/// <summary>
/// Threads a correlation id end-to-end through the pipeline:
///   1. Reads <c>X-Correlation-Id</c> from the inbound request (case-insensitive
///      header lookup is provided by ASP.NET). Falls back to a debugging-friendly
///      <c>?correlation-id=</c> query parameter, then to a fresh GUID.
///   2. Validates the inbound value (length cap + printable-ASCII filter) so
///      callers can't poison logs with control characters or megabyte strings.
///   3. Stamps the value onto <see cref="HttpContext.TraceIdentifier"/> so the
///      framework's built-in logger scope (which emits TraceIdentifier) carries
///      it through every downstream log line.
///   4. Mirrors it onto <c>HttpContext.Items["CorrelationId"]</c> for direct
///      access from controllers / services that need the id without re-parsing
///      headers.
///   5. Wraps <c>_next</c> in an <see cref="ILogger.BeginScope"/> populating
///      <c>CorrelationId</c> so structured-log sinks pick it up automatically.
///   6. Echoes the value on the response as <c>X-Correlation-Id</c> for
///      browsers / proxies / SignalR clients that want to stitch logs
///      together with the server.
/// </summary>
public class CorrelationMiddleware
{
    public const string CorrelationIdHeader = "X-Correlation-Id";
    public const string CorrelationIdKey = "CorrelationId";
    private const int MaxIdLength = 128;

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationMiddleware> _logger;

    public CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = GetOrCreateCorrelationId(context);

        // Surface to consumers — both the framework-standard TraceIdentifier
        // (so default logger scope state carries it) and Items (for direct
        // controller/service access).
        context.TraceIdentifier = correlationId;
        context.Items[CorrelationIdKey] = correlationId;

        // Echo on response just before headers flush; only set if no
        // downstream component already provided one.
        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(CorrelationIdHeader))
            {
                context.Response.Headers[CorrelationIdHeader] = correlationId;
            }
            return Task.CompletedTask;
        });

        // Distributed-tracing tag for OpenTelemetry consumers.
        using var activity = Activity.Current?.Source.StartActivity("HTTP Request");
        if (activity != null)
        {
            activity.SetTag("correlation.id", correlationId);
            activity.SetTag("http.method", context.Request.Method);
            activity.SetTag("http.url", context.Request.Path);
            activity.SetTag("user.id", context.User?.Identity?.Name ?? "anonymous");
        }

        // Extract user information for logging context
        ExtractUserContext(context);

        // Logger scope so every log emitted during the request is decorated
        // with CorrelationId without each call site having to remember.
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            [CorrelationIdKey] = correlationId,
        }))
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception in request {CorrelationId} {Method} {Path}",
                    correlationId, context.Request.Method, context.Request.Path);
                throw;
            }
        }
    }

    private static string GetOrCreateCorrelationId(HttpContext context)
    {
        // Inbound header (ASP.NET's StringValues lookup is case-insensitive on
        // the underlying header dictionary).
        if (context.Request.Headers.TryGetValue(CorrelationIdHeader, out var inbound))
        {
            var candidate = inbound.ToString();
            if (IsAcceptable(candidate))
            {
                return candidate;
            }
        }

        // Debugging affordance — let operators pin a correlation id from a
        // browser URL bar without having to craft custom headers.
        if (context.Request.Query.TryGetValue("correlation-id", out var queryCorrelationId))
        {
            var candidate = queryCorrelationId.ToString();
            if (IsAcceptable(candidate))
            {
                return candidate;
            }
        }

        // Fresh id. Short form (12 hex chars) keeps log lines readable while
        // still giving ~48 bits of entropy — collision probability inside a
        // single request lifetime is negligible.
        return Guid.NewGuid().ToString("N")[..12];
    }

    private static bool IsAcceptable(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxIdLength)
        {
            return false;
        }

        foreach (var ch in value)
        {
            // Printable ASCII only — refuse CR/LF/TAB/control bytes that
            // could fold logs or break header serialization downstream.
            if (ch < 0x21 || ch > 0x7E)
            {
                return false;
            }
        }

        return true;
    }

    private void ExtractUserContext(HttpContext context)
    {
        try
        {
            // Extract user ID. ClaimTypes.Name keeps backwards compatibility with
            // tests and any legacy cookie-auth paths; NameIdentifier is the canonical
            // JWT-bearer claim (ASP.NET's DefaultInboundClaimTypeMap rewrites `sub`
            // to NameIdentifier), so without this check every authenticated API call
            // was being logged as "anonymous" in structured logs.
            var userId = context.User?.Identity?.Name ??
                         context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ??
                         context.User?.FindFirst("sub")?.Value ??
                         context.User?.FindFirst("id")?.Value ??
                         "anonymous";

            context.Items["UserId"] = userId;

            // Extract IP address (ForwardedHeaders middleware already processes X-Forwarded-For
            // and updates RemoteIpAddress with the real client IP)
            var ipAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            context.Items["IpAddress"] = ipAddress;

            // Extract user agent
            var userAgent = context.Request.Headers["User-Agent"].FirstOrDefault() ?? "unknown";
            context.Items["UserAgent"] = userAgent;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract user context");
        }
    }
}
