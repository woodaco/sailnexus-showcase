using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using SailNexus.Infrastructure.Boot;

namespace SailNexus.Services;

/// <summary>
/// HTTP message handler that adds authentication headers for Python scraper service requests
/// with enhanced error handling for transient connection failures.
///
/// NOTE: Health checking is now handled by ServiceDiscoveryService.
/// This handler focuses only on authentication (API key, signing) and error handling.
///
/// Handles these transient error scenarios:
/// - Socket errors (connection refused, reset, aborted, timeout)
/// - TaskCanceledException from connection aborts (not user cancellation)
/// - OperationCanceledException from connection issues
/// - IOException from transport layer failures
/// - HttpRequestException with transient inner exceptions
/// </summary>
public class PythonScraperAuthHandler : DelegatingHandler
{
    private readonly ILogger<PythonScraperAuthHandler> _logger;
    private readonly IConfiguration _configuration;
    private readonly IBootGate _bootGate;
    private readonly string? _apiKey;
    private readonly string? _signingSecret;

    public PythonScraperAuthHandler(
        IConfiguration configuration,
        ILogger<PythonScraperAuthHandler> logger,
        IBootGate bootGate)
    {
        _configuration = configuration;
        _logger = logger;
        _bootGate = bootGate;

        // Load secrets eagerly at construction time - IConfiguration is in-memory and fast
        // This prevents blocking on first request with a semaphore
        _apiKey = _configuration["PythonScraperService:ApiKey"];
        _signingSecret = _configuration["PythonScraperService:SigningSecret"];

        if (string.IsNullOrEmpty(_apiKey))
        {
            _logger.LogWarning("PythonScraperAuthHandler: No API key found in configuration at 'PythonScraperService:ApiKey'");
        }
        else
        {
            _logger.LogDebug("PythonScraperAuthHandler: API key loaded successfully (length: {Length})", _apiKey.Length);
        }

        if (string.IsNullOrEmpty(_signingSecret))
        {
            _logger.LogDebug("PythonScraperAuthHandler: No signing secret found - signed endpoints will not include signatures");
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("PythonScraperAuthHandler: Processing request {Method} {Uri}", request.Method, request.RequestUri);

        // Add per-request X-Request-ID for correlation
        if (!request.Headers.Contains("X-Request-ID"))
        {
            request.Headers.TryAddWithoutValidation("X-Request-ID",
                System.Diagnostics.Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString());
        }

        // Add API key header if configured (loaded eagerly in constructor)
        // Check if header already exists to prevent duplication (which causes 130-char key vs expected 64)
        if (!string.IsNullOrEmpty(_apiKey) && !request.Headers.Contains("X-API-Key"))
        {
            request.Headers.Add("X-API-Key", _apiKey);
            _logger.LogDebug("Added API key header to request {Method} {Path}", request.Method, request.RequestUri?.AbsolutePath);
        }

        if (!string.IsNullOrEmpty(_signingSecret) && IsSignedEndpoint(request.RequestUri?.AbsolutePath))
        {
            await AddRequestSignatureAsync(request);
        }

        return await SendWithRetryAsync(request, cancellationToken);
    }

    /// <summary>
    /// Sends request - NO RETRIES, NO EXCEPTIONS.
    /// CRITICAL: This method NEVER throws exceptions. It always returns an HTTP response.
    /// If the request fails, it returns HTTP 503 with error details in the body.
    /// This prevents debugger breaks during development.
    /// </summary>
    private async Task<HttpResponseMessage> SendWithRetryAsync(HttpRequestMessage originalRequest, CancellationToken cancellationToken)
    {
        // If cancellation is already requested, return immediately
        if (cancellationToken.IsCancellationRequested)
        {
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{\"error\": \"Request cancelled\", \"status\": \"cancelled\"}"),
                ReasonPhrase = "Request Cancelled"
            };
        }

        try
        {
            _logger.LogDebug("🔧 Sending request {Method} {Uri}", originalRequest.Method, originalRequest.RequestUri);

            // Call the base handler to send the request
            var response = await base.SendAsync(originalRequest, cancellationToken);
            return response;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Timeout — the request took too long but the caller did NOT cancel
            _logger.LogWarning(ex, "⏱️ Request timed out for {Method} {Uri} (TaskCanceledException, not caller cancellation). InnerException: {Inner}",
                originalRequest.Method, originalRequest.RequestUri, ex.InnerException?.Message ?? "none");

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent($"{{\"error\": \"Request timed out: {ex.Message.Replace("\"", "\\\"")}\", \"exception_type\": \"TaskCanceledException\", \"status\": \"timeout\"}}"),
                ReasonPhrase = "Python Service Request Timed Out"
            };
        }
        catch (OperationCanceledException ex)
        {
            // Caller-initiated cancellation (e.g. Hangfire shutdown, CancellationToken fired)
            _logger.LogInformation("🛑 Request cancelled by caller for {Method} {Uri}: {Error}",
                originalRequest.Method, originalRequest.RequestUri, ex.Message);

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent($"{{\"error\": \"Request cancelled: {ex.Message.Replace("\"", "\\\"")}\", \"exception_type\": \"OperationCanceledException\", \"status\": \"cancelled\"}}"),
                ReasonPhrase = "Request Cancelled"
            };
        }
        catch (HttpRequestException ex)
        {
            // Connection failure (refused, reset, DNS, etc.). Downgrade to
            // DBG while we're still inside the PythonScraper boot grace
            // (and the readiness signal hasn't fired) — every probe during
            // that window is expected to fail and was flooding the WRN feed.
            // After grace closes or the signal fires, this becomes a real
            // production warning that warrants WRN.
            var pythonReady = _bootGate.IsSignaled(BootSignals.PythonScraperReachable)
                              || _bootGate.ShouldLogAsWarning(BootGraceKeys.PythonScraper);
            if (pythonReady)
            {
                _logger.LogWarning("Connection failed for {Method} {Uri}: {Error}",
                    originalRequest.Method, originalRequest.RequestUri, ex.Message);
            }
            else
            {
                _logger.LogDebug("Connection failed for {Method} {Uri}: {Error} (python-scraper still warming)",
                    originalRequest.Method, originalRequest.RequestUri, ex.Message);
            }

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent($"{{\"error\": \"Connection failed: {ex.Message.Replace("\"", "\\\"")}\", \"exception_type\": \"HttpRequestException\", \"status\": \"connection_failed\"}}"),
                ReasonPhrase = "Python Service Unavailable"
            };
        }
        catch (Exception ex) when (ex is SocketException or IOException or TimeoutException)
        {
            // Transport-layer failures — same downgrade policy as
            // HttpRequestException above.
            var pythonReady = _bootGate.IsSignaled(BootSignals.PythonScraperReachable)
                              || _bootGate.ShouldLogAsWarning(BootGraceKeys.PythonScraper);
            if (pythonReady)
            {
                _logger.LogWarning("Transport error for {Method} {Uri}: [{ExceptionType}] {Error}",
                    originalRequest.Method, originalRequest.RequestUri, ex.GetType().Name, ex.Message);
            }
            else
            {
                _logger.LogDebug("Transport error for {Method} {Uri}: [{ExceptionType}] {Error} (python-scraper still warming)",
                    originalRequest.Method, originalRequest.RequestUri, ex.GetType().Name, ex.Message);
            }

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent($"{{\"error\": \"Transport error: {ex.Message.Replace("\"", "\\\"")}\", \"exception_type\": \"{ex.GetType().Name}\", \"status\": \"transport_error\"}}"),
                ReasonPhrase = "Python Service Transport Error"
            };
        }
        catch (Exception ex)
        {
            // Catch-all for truly unexpected exceptions - return 503 response
            _logger.LogError(ex, "Unexpected error for {Method} {Uri}: [{ExceptionType}] {Error}. InnerException: {Inner}",
                originalRequest.Method, originalRequest.RequestUri, ex.GetType().Name, ex.Message, ex.InnerException?.Message ?? "none");

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent($"{{\"error\": \"Unexpected error: {ex.Message.Replace("\"", "\\\"")}\", \"exception_type\": \"{ex.GetType().Name}\", \"status\": \"error\"}}"),
                ReasonPhrase = "Unexpected Error"
            };
        }
    }

    private bool IsSignedEndpoint(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var signedEndpoints = new[]
        {
            "/api/v1/scrape/start",
            "/api/v1/scrape/stop",
            "/api/v1/workers/create",
            "/api/v1/workers/start",
            "/api/v1/workers/stop"
        };

        return signedEndpoints.Any(endpoint => path.Contains(endpoint));
    }

    private async Task AddRequestSignatureAsync(HttpRequestMessage request)
    {
        try
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var method = request.Method.Method.ToUpper();
            var path = request.RequestUri?.AbsolutePath ?? "";

            // Read request body for signature
            var body = "";
            if (request.Content != null)
            {
                body = await request.Content.ReadAsStringAsync();
            }

            var stringToSign = $"{method}\n{path}\n{timestamp}\n{body}";

            // Create HMAC signature
            var signature = CreateHmacSignature(stringToSign, _signingSecret!);

            request.Headers.Add("X-Signature", signature);
            request.Headers.Add("X-Timestamp", timestamp.ToString());

            _logger.LogDebug("Added request signature for {Method} {Path}", method, path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding request signature");
        }
    }

    private static string CreateHmacSignature(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToBase64String(hash);
    }
}
