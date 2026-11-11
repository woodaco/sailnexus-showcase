using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Infrastructure;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Helpers for returning sanitized 500-class error responses from
/// scraper-area controllers. The exception (with stack and inner-exception
/// chain) is logged by the caller; the HTTP body never carries
/// <c>ex.Message</c>, only a generic operator-friendly description and the
/// per-request correlation id so users can quote it to support.
/// </summary>
internal static class ScraperErrorResults
{
    /// <summary>
    /// Build a 500 response with a generic error message and the current
    /// request's correlation id. Callers MUST log the underlying exception
    /// with the same correlation id before returning this so on-call can
    /// reconstruct context from the user-quoted id.
    /// </summary>
    public static ObjectResult ServerError(HttpContext httpContext, string message)
    {
        var correlationId = ResolveCorrelationId(httpContext);
        return new ObjectResult(new
        {
            error = message,
            correlationId,
        })
        {
            StatusCode = StatusCodes.Status500InternalServerError,
        };
    }

    /// <summary>
    /// Build a sanitized response at the given status code with a generic
    /// operator-friendly message and the per-request correlation id. Use
    /// this for non-500 error replies (BadRequest/NotFound/etc.) when the
    /// underlying exception message must NOT be echoed back to the caller.
    /// </summary>
    public static ObjectResult Sanitized(HttpContext httpContext, int statusCode, string message)
    {
        var correlationId = ResolveCorrelationId(httpContext);
        return new ObjectResult(new
        {
            error = message,
            correlationId,
        })
        {
            StatusCode = statusCode,
        };
    }

    /// <summary>
    /// Sanitized envelope variant ({ success=false, error, correlationId })
    /// at the given status code.
    /// </summary>
    public static ObjectResult SanitizedEnvelope(HttpContext httpContext, int statusCode, string message)
    {
        var correlationId = ResolveCorrelationId(httpContext);
        return new ObjectResult(new
        {
            success = false,
            error = message,
            correlationId,
        })
        {
            StatusCode = statusCode,
        };
    }

    /// <summary>
    /// Variant for endpoints that follow the <c>{ success, error }</c>
    /// envelope shape (e.g. callbacks, lab runs).
    /// </summary>
    public static ObjectResult ServerErrorEnvelope(HttpContext httpContext, string message)
    {
        var correlationId = ResolveCorrelationId(httpContext);
        return new ObjectResult(new
        {
            success = false,
            error = message,
            correlationId,
        })
        {
            StatusCode = StatusCodes.Status500InternalServerError,
        };
    }

    private static string ResolveCorrelationId(HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(CorrelationMiddleware.CorrelationIdKey, out var fromItems)
            && fromItems is string s && !string.IsNullOrWhiteSpace(s))
        {
            return s;
        }
        return httpContext.TraceIdentifier;
    }
}
