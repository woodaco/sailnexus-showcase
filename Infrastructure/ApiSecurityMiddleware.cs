using SailNexus.Constants;
using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// API security middleware with rate limiting, DDoS protection, and API versioning
/// </summary>
public class ApiSecurityMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiSecurityMiddleware> _logger;
    private readonly ApiSecurityConfiguration _config;
    private readonly IServiceProvider _serviceProvider;
    private static readonly ConcurrentDictionary<string, SecurityClientMetrics> _clientMetrics = new();
    private static readonly ConcurrentDictionary<string, DateTime> _blockedClients = new();
    private static int _requestCounter;
    private const int CleanupEveryNRequests = 1000;
    private static readonly TimeSpan StaleEntryThreshold = TimeSpan.FromHours(1);

    public ApiSecurityMiddleware(
        RequestDelegate next,
        ILogger<ApiSecurityMiddleware> logger,
        IConfiguration configuration,
        IServiceProvider serviceProvider)
    {
        _next = next;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _config = configuration.GetSection(ConfigurationKeys.SecurityApiSecurity).Get<ApiSecurityConfiguration>()
                 ?? new ApiSecurityConfiguration();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var startTime = DateTime.UtcNow;
        var clientId = GetClientIdentifier(context);

        // Periodic cleanup of stale entries to prevent unbounded memory growth
        if (Interlocked.Increment(ref _requestCounter) % CleanupEveryNRequests == 0)
        {
            CleanupStaleEntries();
        }

        try
        {
            // Check if client is blocked
            if (IsClientBlocked(clientId))
            {
                await HandleBlockedClientAsync(context, clientId);
                return;
            }

            // Apply rate limiting
            if (_config.EnableRateLimiting && !await CheckRateLimitAsync(context, clientId))
            {
                await HandleRateLimitExceededAsync(context, clientId);
                return;
            }

            // Check for DDoS patterns
            if (_config.EnableDdosProtection && await DetectDdosPatternAsync(context, clientId))
            {
                await HandleDdosDetectionAsync(context, clientId);
                return;
            }

            // Validate API key if required
            if (_config.RequireApiKey && !await ValidateApiKeyAsync(context))
            {
                await HandleInvalidApiKeyAsync(context, clientId);
                return;
            }

            // Apply CORS if enabled
            if (_config.EnableCors)
            {
                ApplyCorsHeaders(context);
            }

            // Check API version
            if (_config.EnableVersioning && !ValidateApiVersion(context))
            {
                await HandleInvalidVersionAsync(context, clientId);
                return;
            }

            // Update client metrics
            UpdateClientMetrics(clientId, context.Request);

            // Continue to next middleware
            await _next(context);

            // Log successful request
            LogRequestMetrics(context, clientId, startTime);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in API security middleware for client {ClientId}", clientId);
            throw;
        }
    }

    private bool IsClientBlocked(string clientId)
    {
        if (!_blockedClients.TryGetValue(clientId, out var blockedUntil))
            return false;

        if (DateTime.UtcNow > blockedUntil)
        {
            _blockedClients.TryRemove(clientId, out _);
            return false;
        }

        return true;
    }

    private Task<bool> CheckRateLimitAsync(HttpContext context, string clientId)
    {
        var endpoint = GetEndpointIdentifier(context);
        var rateLimitKey = $"{clientId}:{endpoint}";

        // Get rate limit for this endpoint
        var rateLimit = GetRateLimitForEndpoint(context);
        if (rateLimit == null) return Task.FromResult(true);

        var metrics = _clientMetrics.GetOrAdd(clientId, _ => new SecurityClientMetrics());
        var window = TimeSpan.FromMinutes(rateLimit.WindowMinutes);
        var now = DateTime.UtcNow;

        lock (metrics)
        {
            // Clean old requests
            metrics.Requests.RemoveAll(r => now - r.Timestamp > window);

            // Check if limit exceeded
            var requestsInWindow = metrics.Requests.Count(r => r.Endpoint == endpoint);
            if (requestsInWindow >= rateLimit.RequestsPerWindow)
            {
                metrics.RateLimitViolations++;

                // Block client if too many violations
                if (metrics.RateLimitViolations >= _config.MaxRateLimitViolations)
                {
                    var blockDuration = TimeSpan.FromMinutes(_config.BlockDurationMinutes);
                    _blockedClients[clientId] = DateTime.UtcNow.Add(blockDuration);

                    _logger.LogWarning("Client {ClientId} blocked for {Duration} minutes due to rate limit violations",
                        clientId, _config.BlockDurationMinutes);
                }

                return Task.FromResult(false);
            }

            // Add current request
            metrics.Requests.Add(new RequestInfo
            {
                Timestamp = now,
                Endpoint = endpoint,
                Method = context.Request.Method
            });
        }

        return Task.FromResult(true);
    }

    private Task<bool> DetectDdosPatternAsync(HttpContext context, string clientId)
    {
        var metrics = _clientMetrics.GetOrAdd(clientId, _ => new SecurityClientMetrics());
        var now = DateTime.UtcNow;
        var suspiciousWindow = TimeSpan.FromMinutes(1);

        lock (metrics)
        {
            // Check for suspicious patterns
            var recentRequests = metrics.Requests.Where(r => now - r.Timestamp <= suspiciousWindow).ToList();

            // Pattern 1: Too many requests in short time
            if (recentRequests.Count > _config.DdosRequestThreshold)
            {
                return Task.FromResult(true);
            }

            // Pattern 2: Rapid-fire requests to same endpoint
            var endpointGroups = recentRequests.GroupBy(r => r.Endpoint);
            foreach (var group in endpointGroups)
            {
                if (group.Count() > _config.DdosEndpointThreshold)
                {
                    return Task.FromResult(true);
                }
            }

            // Pattern 3: Check request timing patterns (looking for bot-like behavior)
            if (recentRequests.Count >= 10)
            {
                var intervals = recentRequests
                    .OrderBy(r => r.Timestamp)
                    .Skip(1)
                    .Zip(recentRequests.OrderBy(r => r.Timestamp), (current, previous) =>
                        (current.Timestamp - previous.Timestamp).TotalMilliseconds)
                    .ToList();

                // Check for too-regular intervals (bot behavior)
                if (intervals.Count > 5)
                {
                    var avgInterval = intervals.Average();
                    var variance = intervals.Sum(i => (i - avgInterval) * (i - avgInterval)) / intervals.Count;
                    var stdDev = Math.Sqrt(variance);

                    // If requests are too regular (low variance), it might be a bot
                    if (stdDev < 50 && avgInterval < 1000) // Less than 50ms variation, under 1 second intervals
                    {
                        return Task.FromResult(true);
                    }
                }
            }
        }

        return Task.FromResult(false);
    }

    private async Task<bool> ValidateApiKeyAsync(HttpContext context)
    {
        var apiKey = ExtractApiKey(context);
        if (string.IsNullOrEmpty(apiKey))
        {
            return false;
        }

        // Check if API key is valid
        using var scope = _serviceProvider.CreateScope();
        var apiKeyService = scope.ServiceProvider.GetService<IApiKeyService>();

        if (apiKeyService == null)
        {
            _logger.LogWarning("API key service not available");
            return false;
        }

        var isValid = await apiKeyService.ValidateApiKeyAsync(apiKey);
        if (isValid)
        {
            // Add API key info to context for downstream use
            context.Items["ApiKeyId"] = await apiKeyService.GetApiKeyIdAsync(apiKey);
        }

        return isValid;
    }

    private void ApplyCorsHeaders(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.FirstOrDefault();
        var allowedOrigins = _config.CorsConfiguration?.AllowedOrigins ?? Array.Empty<string>();

        if (!string.IsNullOrEmpty(origin) && IsOriginAllowed(origin, allowedOrigins))
        {
            context.Response.Headers["Access-Control-Allow-Origin"] = origin;

            if (_config.CorsConfiguration?.AllowCredentials == true)
            {
                context.Response.Headers["Access-Control-Allow-Credentials"] = "true";
            }
        }

        if (_config.CorsConfiguration?.AllowedMethods?.Any() == true)
        {
            context.Response.Headers["Access-Control-Allow-Methods"] =
                string.Join(", ", _config.CorsConfiguration.AllowedMethods);
        }

        if (_config.CorsConfiguration?.AllowedHeaders?.Any() == true)
        {
            context.Response.Headers["Access-Control-Allow-Headers"] =
                string.Join(", ", _config.CorsConfiguration.AllowedHeaders);
        }

        if (_config.CorsConfiguration?.MaxAge > 0)
        {
            context.Response.Headers["Access-Control-Max-Age"] =
                _config.CorsConfiguration.MaxAge.ToString();
        }
    }

    private bool ValidateApiVersion(HttpContext context)
    {
        var version = ExtractApiVersion(context);
        if (string.IsNullOrEmpty(version))
        {
            // If no version specified, use default
            version = _config.VersioningConfiguration?.DefaultVersion ?? "1.0";
        }

        var supportedVersions = _config.VersioningConfiguration?.SupportedVersions ?? new[] { "1.0" };
        return supportedVersions.Contains(version, StringComparer.OrdinalIgnoreCase);
    }

    private void UpdateClientMetrics(string clientId, HttpRequest request)
    {
        var metrics = _clientMetrics.GetOrAdd(clientId, _ => new SecurityClientMetrics());

        lock (metrics)
        {
            metrics.TotalRequests++;
            metrics.LastRequestTime = DateTime.UtcNow;

            // Track user agent
            var userAgent = request.Headers.UserAgent.ToString();
            if (!string.IsNullOrEmpty(userAgent))
            {
                metrics.UserAgents.Add(userAgent);
                if (metrics.UserAgents.Count > 10) // Keep only last 10
                {
                    metrics.UserAgents.RemoveAt(0);
                }
            }

            // Track endpoints
            var path = request.Path.Value ?? "/";
            var method = request.Method;
            var normalizedPath = NormalizePath(path);
            var endpoint = $"{method}:{normalizedPath}";
            if (!metrics.EndpointsAccessed.Contains(endpoint))
            {
                metrics.EndpointsAccessed.Add(endpoint);
            }
        }
    }

    private void LogRequestMetrics(HttpContext context, string clientId, DateTime startTime)
    {
        var duration = (DateTime.UtcNow - startTime).TotalMilliseconds;
        var statusCode = context.Response.StatusCode;
        var method = context.Request.Method;
        var path = context.Request.Path.Value;

        _logger.LogDebug("API request completed: {Method} {Path} -> {StatusCode} ({Duration}ms) [Client: {ClientId}]",
            method, path, statusCode, duration, clientId);

        // Log metrics for monitoring
        if (duration > _config.SlowRequestThresholdMs)
        {
            _logger.LogWarning("Slow API request detected: {Method} {Path} took {Duration}ms [Client: {ClientId}]",
                method, path, duration, clientId);
        }
    }

    /// <summary>
    /// Remove stale client metrics and expired blocked client entries to prevent unbounded memory growth.
    /// Called every N requests as a lightweight periodic cleanup.
    /// </summary>
    private void CleanupStaleEntries()
    {
        var now = DateTime.UtcNow;

        // Clean up expired blocked clients
        var expiredBlocks = _blockedClients.ToArray()
            .Where(kvp => now > kvp.Value)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var clientId in expiredBlocks)
        {
            _blockedClients.TryRemove(clientId, out _);
        }

        // Clean up stale client metrics (no activity in over 1 hour)
        var staleMetrics = _clientMetrics.ToArray()
            .Where(kvp =>
            {
                lock (kvp.Value)
                {
                    return now - kvp.Value.LastRequestTime > StaleEntryThreshold;
                }
            })
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var clientId in staleMetrics)
        {
            _clientMetrics.TryRemove(clientId, out _);
        }

        if (expiredBlocks.Count > 0 || staleMetrics.Count > 0)
        {
            _logger.LogDebug("ApiSecurityMiddleware cleanup: removed {BlockedCount} expired blocks, {MetricsCount} stale client metrics",
                expiredBlocks.Count, staleMetrics.Count);
        }
    }

    private async Task HandleBlockedClientAsync(HttpContext context, string clientId)
    {
        _logger.LogWarning("Blocked client attempted access: {ClientId}", clientId);

        await WriteErrorResponseAsync(context, HttpStatusCode.TooManyRequests,
            "Client is temporarily blocked due to policy violations", "CLIENT_BLOCKED");
    }

    private async Task HandleRateLimitExceededAsync(HttpContext context, string clientId)
    {
        _logger.LogWarning("Rate limit exceeded for client: {ClientId}", clientId);

        var rateLimit = GetRateLimitForEndpoint(context);
        var retryAfter = rateLimit?.WindowMinutes * 60 ?? 60;

        context.Response.Headers["Retry-After"] = retryAfter.ToString();

        await WriteErrorResponseAsync(context, HttpStatusCode.TooManyRequests,
            "Rate limit exceeded", "RATE_LIMIT_EXCEEDED");
    }

    private async Task HandleDdosDetectionAsync(HttpContext context, string clientId)
    {
        _logger.LogWarning("DDoS pattern detected for client: {ClientId}", clientId);

        // Block client for longer duration
        var blockDuration = TimeSpan.FromMinutes(_config.DdosBlockDurationMinutes);
        _blockedClients[clientId] = DateTime.UtcNow.Add(blockDuration);

        await WriteErrorResponseAsync(context, HttpStatusCode.TooManyRequests,
            "Suspicious traffic pattern detected", "DDOS_PROTECTION");
    }

    private async Task HandleInvalidApiKeyAsync(HttpContext context, string clientId)
    {
        _logger.LogWarning("Invalid API key for client: {ClientId}", clientId);

        await WriteErrorResponseAsync(context, HttpStatusCode.Unauthorized,
            "Invalid or missing API key", "INVALID_API_KEY");
    }

    private async Task HandleInvalidVersionAsync(HttpContext context, string clientId)
    {
        _logger.LogWarning("Invalid API version for client: {ClientId}", clientId);

        var supportedVersions = _config.VersioningConfiguration?.SupportedVersions ?? Array.Empty<string>();

        await WriteErrorResponseAsync(context, HttpStatusCode.BadRequest,
            $"Unsupported API version. Supported versions: {string.Join(", ", supportedVersions)}",
            "INVALID_API_VERSION");
    }

    private async Task WriteErrorResponseAsync(HttpContext context, HttpStatusCode statusCode, string message, string errorCode)
    {
        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";

        var response = new
        {
            error = errorCode,
            message = message,
            timestamp = DateTime.UtcNow,
            correlationId = context.TraceIdentifier
        };

        var jsonResponse = JsonSerializer.Serialize(response);
        await context.Response.WriteAsync(jsonResponse);
    }

    private string GetClientIdentifier(HttpContext context)
    {
        // Try different client identification methods
        var clientId = new StringBuilder();

        // Primary: IP address
        var remoteIp = GetClientIpAddress(context);
        clientId.Append(remoteIp);

        // Secondary: API key if present
        var apiKey = ExtractApiKey(context);
        if (!string.IsNullOrEmpty(apiKey))
        {
            var hashString = CryptoUtility.ComputeSha256(apiKey).ToUpperInvariant()[..8];
            clientId.Append($":{hashString}");
        }

        // Tertiary: User agent hash (for additional differentiation)
        var userAgent = context.Request.Headers.UserAgent.ToString();
        if (!string.IsNullOrEmpty(userAgent))
        {
            var hashString = CryptoUtility.ComputeSha256(userAgent).ToUpperInvariant()[..4];
            clientId.Append($":{hashString}");
        }

        return clientId.ToString();
    }

    private static string GetClientIpAddress(HttpContext context)
    {
        // ForwardedHeaders middleware already processes X-Forwarded-For
        // and updates RemoteIpAddress with the real client IP.
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private string GetEndpointIdentifier(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "/";
        var method = context.Request.Method;

        // Normalize path to remove IDs and dynamic segments
        var normalizedPath = NormalizePath(path);

        return $"{method}:{normalizedPath}";
    }

    private string NormalizePath(string path)
    {
        // Replace numeric IDs with placeholder
        var normalized = System.Text.RegularExpressions.Regex.Replace(path, @"/\d+", "/{id}");

        // Replace GUIDs with placeholder
        normalized = System.Text.RegularExpressions.Regex.Replace(normalized,
            @"/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", "/{guid}");

        return normalized.ToLowerInvariant();
    }

    private RateLimitConfig? GetRateLimitForEndpoint(HttpContext context)
    {
        var endpoint = GetEndpointIdentifier(context);

        // Check for specific endpoint limits
        var endpointLimits = _config.EndpointLimits;
        if (endpointLimits.TryGetValue(endpoint, out var specificLimit))
        {
            return specificLimit;
        }

        // Check for pattern-based limits
        foreach (var patternLimit in _config.PatternLimits)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(endpoint, patternLimit.Key,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                return patternLimit.Value;
            }
        }

        // Return default limit
        return _config.DefaultRateLimit;
    }

    private string? ExtractApiKey(HttpContext context)
    {
        // Check header
        if (context.Request.Headers.TryGetValue("X-API-Key", out var headerKey))
        {
            return headerKey.FirstOrDefault();
        }

        // Check Authorization header (Bearer token format)
        if (context.Request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var authValue = authHeader.FirstOrDefault();
            if (authValue?.StartsWith("ApiKey ", StringComparison.OrdinalIgnoreCase) == true)
            {
                return authValue.Substring(7);
            }
        }

        // Check query parameter
        if (context.Request.Query.TryGetValue("api_key", out var queryKey))
        {
            return queryKey.FirstOrDefault();
        }

        return null;
    }

    private string? ExtractApiVersion(HttpContext context)
    {
        // Check header
        if (context.Request.Headers.TryGetValue("X-API-Version", out var headerVersion))
        {
            return headerVersion.FirstOrDefault();
        }

        // Check Accept header
        var acceptHeader = context.Request.Headers.Accept.ToString();
        var versionMatch = System.Text.RegularExpressions.Regex.Match(acceptHeader, @"version=([0-9\.]+)");
        if (versionMatch.Success)
        {
            return versionMatch.Groups[1].Value;
        }

        // Check query parameter
        if (context.Request.Query.TryGetValue("version", out var queryVersion))
        {
            return queryVersion.FirstOrDefault();
        }

        // Check path version
        var pathMatch = System.Text.RegularExpressions.Regex.Match(context.Request.Path.Value ?? "", @"/v([0-9\.]+)/");
        if (pathMatch.Success)
        {
            return pathMatch.Groups[1].Value;
        }

        return null;
    }

    private bool IsOriginAllowed(string origin, string[] allowedOrigins)
    {
        if (allowedOrigins.Contains("*")) return true;

        return allowedOrigins.Any(allowed =>
        {
            if (allowed.StartsWith("*."))
            {
                var domain = allowed.Substring(2);
                return origin.EndsWith(domain, StringComparison.OrdinalIgnoreCase);
            }
            return string.Equals(allowed, origin, StringComparison.OrdinalIgnoreCase);
        });
    }
}

// Configuration and supporting classes
public class ApiSecurityConfiguration
{
    public bool EnableRateLimiting { get; set; } = true;
    public bool EnableDdosProtection { get; set; } = true;
    public bool RequireApiKey { get; set; } = false;
    public bool EnableCors { get; set; } = true;
    public bool EnableVersioning { get; set; } = true;

    public RateLimitConfig DefaultRateLimit { get; set; } = new() { RequestsPerWindow = 1000, WindowMinutes = 1 };
    public Dictionary<string, RateLimitConfig> EndpointLimits { get; set; } = new();
    public Dictionary<string, RateLimitConfig> PatternLimits { get; set; } = new();

    public int MaxRateLimitViolations { get; set; } = 5;
    public int BlockDurationMinutes { get; set; } = 15;
    public int DdosRequestThreshold { get; set; } = 100;
    public int DdosEndpointThreshold { get; set; } = 50;
    public int DdosBlockDurationMinutes { get; set; } = 60;
    public int SlowRequestThresholdMs { get; set; } = 5000;

    public CorsConfiguration? CorsConfiguration { get; set; }
    public VersioningConfiguration? VersioningConfiguration { get; set; }
}

public class RateLimitConfig
{
    public int RequestsPerWindow { get; set; }
    public int WindowMinutes { get; set; }
}

public class CorsConfiguration
{
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
    public string[] AllowedMethods { get; set; } = Array.Empty<string>();
    public string[] AllowedHeaders { get; set; } = Array.Empty<string>();
    public int MaxAge { get; set; } = 86400;
    public bool AllowCredentials { get; set; } = false;

    // Computed properties for security auditing
    public bool IsWildcardOriginUsed => AllowedOrigins.Contains("*");
    public bool IsSecure => !IsWildcardOriginUsed || !AllowCredentials;
}

public class VersioningConfiguration
{
    public string[] SupportedVersions { get; set; } = Array.Empty<string>();
    public string DefaultVersion { get; set; } = "1.0";
}

public class SecurityClientMetrics
{
    public List<RequestInfo> Requests { get; } = new();
    public int TotalRequests { get; set; }
    public int RateLimitViolations { get; set; }
    public DateTime LastRequestTime { get; set; }
    public List<string> UserAgents { get; } = new();
    public HashSet<string> EndpointsAccessed { get; } = new();
}

public class RequestInfo
{
    public DateTime Timestamp { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
}

// API Key service interface (would be implemented separately)
public interface IApiKeyService
{
    Task<bool> ValidateApiKeyAsync(string apiKey);
    Task<string?> GetApiKeyIdAsync(string apiKey);
}

/// <summary>
/// Extension methods for registering API security middleware
/// </summary>
public static class ApiSecurityMiddlewareExtensions
{
    public static IApplicationBuilder UseApiSecurity(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<ApiSecurityMiddleware>();
    }
}
