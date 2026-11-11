using Microsoft.AspNetCore.Mvc;

namespace SailNexus.Infrastructure;

/// <summary>
/// Extension methods for returning scraped HTML safely with a restrictive CSP
/// that blocks all script execution.
/// </summary>
public static class SafeHtmlContentResult
{
    /// <summary>
    /// Returns HTML content with a restrictive Content-Security-Policy that
    /// blocks all scripts, preventing XSS from scraped/user-controlled HTML.
    /// </summary>
    public static ContentResult SafeHtmlContent(this ControllerBase controller, string html)
    {
        // Override the global CSP with a restrictive one for scraped HTML
        controller.Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; " +
            "style-src 'unsafe-inline'; " +
            "img-src data: https:; " +
            "font-src data: https:; " +
            "base-uri 'none'; " +
            "form-action 'none'; " +
            "frame-ancestors 'self'";

        // Allow embedding in our own iframe (frame-ancestors 'self' takes precedence)
        controller.Response.Headers.Remove("X-Frame-Options");

        return new ContentResult
        {
            Content = html,
            ContentType = "text/html; charset=utf-8",
            StatusCode = 200
        };
    }
}
