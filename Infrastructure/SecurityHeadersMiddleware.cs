using System.Security.Cryptography;

namespace SailNexus.Infrastructure;

public class SecurityHeadersMiddleware
{
    /// <summary>
    /// HttpContext.Items key for the per-request CSP nonce. Use this to
    /// stamp inline &lt;script nonce="..."&gt; tags rendered by the backend.
    /// </summary>
    public const string CspNonceItemKey = "CSP-Nonce";

    private readonly RequestDelegate _next;
    private readonly IInlineScriptHashProvider _inlineScriptHashes;

    public SecurityHeadersMiddleware(RequestDelegate next, IInlineScriptHashProvider inlineScriptHashes)
    {
        _next = next;
        _inlineScriptHashes = inlineScriptHashes;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Generate a per-request nonce up-front so downstream view code can
        // read it from HttpContext.Items even after the response starts.
        var nonce = GenerateNonce();
        context.Items[CspNonceItemKey] = nonce;

        // Only add headers if response hasn't started
        if (!context.Response.HasStarted)
        {
            // Add security headers
            var headers = context.Response.Headers;

            // Prevent clickjacking
            headers.TryAdd("X-Frame-Options", "DENY");

            // Prevent MIME type sniffing
            headers.TryAdd("X-Content-Type-Options", "nosniff");

            // Enable XSS protection
            headers.TryAdd("X-XSS-Protection", "1; mode=block");

            // Referrer policy
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");

            // Content Security Policy (strict, hybrid nonce + hash).
            //
            // script-src strategy:
            //   'self'        — bundled SvelteKit chunks (e.g. /_app/immutable/*.js)
            //   'nonce-{X}'   — server-rendered inline <script nonce="{X}"> in
            //                   Razor/error pages. Read from
            //                   HttpContext.Items[SecurityHeadersMiddleware.CspNonceItemKey].
            //   'sha256-...'  — SvelteKit static-build inline bootstrap blocks.
            //                   Hashes computed once at startup by
            //                   IInlineScriptHashProvider from every HTML shell
            //                   under the deployed wwwroot/dist (index.html,
            //                   app.html, prerendered pages). CSP3 nonces+hashes
            //                   coexist; a script is allowed if it matches
            //                   either.
            //
            // font-src includes data: so the bundled @fontsource/*
            // base64-embedded WOFF2/WOFF fonts load on real users. Without
            // it, the page falls back to system fonts.
            var inlineHashes = _inlineScriptHashes.ScriptSrcHashes;
            var scriptSrc = inlineHashes.Count == 0
                ? $"script-src 'self' 'nonce-{nonce}'; "
                : $"script-src 'self' 'nonce-{nonce}' {string.Join(' ', inlineHashes)}; ";

            // Only emit `upgrade-insecure-requests` when the request itself is
            // already HTTPS. On HTTP origins (local dev, e2e stack on
            // http://localhost:7108) the directive forces the browser to
            // rewrite every same-origin sub-resource URL to https://, and the
            // upgraded request fails because Kestrel does not listen on TLS at
            // that port — manifesting as "downloadable font: download failed"
            // / Failed to load resource for every fontsource/* asset, even
            // though the original HTTP URL serves 200. Production is HTTPS
            // end-to-end so the directive applies normally there.
            var upgradeDirective = context.Request.IsHttps
                ? "; upgrade-insecure-requests"
                : string.Empty;
            headers.TryAdd("Content-Security-Policy",
                "default-src 'self'; " +
                scriptSrc +
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
                "img-src 'self' data: https:; " +
                "connect-src 'self' https: wss:; " +
                "font-src 'self' data: https://fonts.gstatic.com; " +
                "object-src 'none'; " +
                "base-uri 'self'; " +
                "form-action 'self'; " +
                "frame-ancestors 'none'" +
                upgradeDirective);

            // Permissions Policy (formerly Feature Policy)
            headers.TryAdd("Permissions-Policy",
                "camera=(), " +
                "microphone=(), " +
                "geolocation=(self), " +
                "payment=(), " +
                "usb=(), " +
                "magnetometer=(), " +
                "accelerometer=(), " +
                "gyroscope=()");

            // Strict Transport Security (HTTPS only)
            // ForwardedHeaders middleware (configured in Program.cs) already processes X-Forwarded-Proto
            // and updates Request.IsHttps, so we only need to check IsHttps here.
            var isHttps = context.Request.IsHttps;
            if (isHttps)
            {
                headers.TryAdd("Strict-Transport-Security", "max-age=31536000; includeSubDomains; preload");
            }

            // Cross-Origin Embedder Policy - using credentialless to allow external resources
            headers.TryAdd("Cross-Origin-Embedder-Policy", "credentialless");

            // Cross-Origin Opener Policy - same-origin-allow-popups for OAuth flows
            headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin-allow-popups");

            // Cross-Origin Resource Policy - cross-origin to allow CDN resources
            headers.TryAdd("Cross-Origin-Resource-Policy", "cross-origin");

            // Expect-CT header for certificate transparency
            if (isHttps)
            {
                headers.TryAdd("Expect-CT", "max-age=86400, enforce");
            }

            // Add custom security headers
            // Note: Removed X-Robots-Tag to allow search engine indexing
            // Add it back if you want to hide the site from search engines
            headers.TryAdd("X-Permitted-Cross-Domain-Policies", "none");
        }

        await _next(context);

        // Remove server information and other identifying headers AFTER calling next
        // These headers may be added by downstream middleware, IIS, or Kestrel
        // so we need to remove them after the response pipeline completes
        if (!context.Response.HasStarted)
        {
            var headers = context.Response.Headers;
            headers.Remove("Server");
            headers.Remove("X-Powered-By");
            headers.Remove("X-AspNet-Version");
            headers.Remove("X-AspNetMvc-Version");
            headers.Remove("X-SourceFiles");
        }
    }

    private static string GenerateNonce()
    {
        // 128 bits of entropy, base64-encoded. CSP3 requires the nonce to be
        // an unguessable per-response value; 16 bytes matches OWASP guidance.
        Span<byte> buffer = stackalloc byte[16];
        RandomNumberGenerator.Fill(buffer);
        return Convert.ToBase64String(buffer);
    }
}
