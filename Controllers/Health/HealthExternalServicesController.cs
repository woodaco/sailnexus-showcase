using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using StackExchange.Redis;

namespace SailNexus.Controllers.Health;

/// <summary>
/// Admin-only health probes for the external services the backend depends
/// on: Qdrant (vector store), FlareSolverr (Cloudflare bypass), and Redis
/// (cache + streams). Each endpoint resolves the effective service URL via
/// <see cref="IHealthManager"/> and performs a live connectivity test.
/// Routed under <c>/api/health</c> to keep the UI's health-dashboard URLs
/// unchanged; only the controller class moved.
/// </summary>
[ApiController]
[Route("api/health")]
[Produces("application/json")]
[Authorize]
public class HealthExternalServicesController : ApiControllerBase
{
    private readonly IHealthManager _healthManager;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ICacheService? _cacheService;
    private readonly ILogger<HealthExternalServicesController> _logger;

    public HealthExternalServicesController(
        IHealthManager healthManager,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<HealthExternalServicesController> logger,
        ICacheService? cacheService = null)
    {
        _healthManager = healthManager;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _cacheService = cacheService;
    }

    [HttpGet("qdrant")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> GetQdrantHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Qdrant health check endpoint called");

        try
        {
            var serviceUrlConfig = await _healthManager.GetServiceUrlConfigurationAsync(cancellationToken);
            if (serviceUrlConfig == null || !serviceUrlConfig.QdrantEnabled)
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Qdrant is disabled in configuration")));
            }

            // Use the effective URL based on environment (Docker vs host)
            var effectiveUrl = serviceUrlConfig.GetEffectiveQdrantUrl();
            _logger.LogDebug("Using Qdrant URL: {Url}", effectiveUrl);

            // Validate URL is not null or empty
            if (string.IsNullOrWhiteSpace(effectiveUrl))
            {
                _logger.LogWarning("Qdrant URL is empty. QdrantUrl={Internal}, QdrantUrlExternal={External}",
                    serviceUrlConfig.QdrantUrl, serviceUrlConfig.QdrantUrlExternal);
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Qdrant URL is not configured. Please update Service URL Configuration.")));
            }

            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = TimeSpan.FromSeconds(5);
            // Qdrant doesn't have a /health endpoint, try root instead
            var response = await httpClient.GetAsync(effectiveUrl.TrimEnd('/'), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(true, Url: effectiveUrl)));
            }
            else
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, $"Qdrant returned status {response.StatusCode}")));
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Qdrant health check failed - connection error");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, $"Connection failed: {ex.Message}")));
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Qdrant health check timed out");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Connection timed out")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Qdrant health check failed");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, ex.Message)));
        }
    }

    /// <summary>
    /// Check FlareSolverr service health
    /// Uses the effective URL based on environment (Docker vs host)
    /// </summary>
    [HttpGet("flaresolverr")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> GetFlareSolverrHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("FlareSolverr health check endpoint called");

        try
        {
            var serviceUrlConfig = await _healthManager.GetServiceUrlConfigurationAsync(cancellationToken);
            if (serviceUrlConfig == null || !serviceUrlConfig.FlareSolverrEnabled)
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "FlareSolverr is disabled in configuration")));
            }

            // Use the effective URL based on environment (Docker vs host)
            var effectiveUrl = serviceUrlConfig.GetEffectiveFlareSolverrUrl();
            _logger.LogDebug("Using FlareSolverr URL: {Url}", effectiveUrl);

            // Validate URL is not null or empty
            if (string.IsNullOrWhiteSpace(effectiveUrl))
            {
                _logger.LogWarning("FlareSolverr URL is empty. FlareSolverrUrl={Internal}, FlareSolverrUrlExternal={External}",
                    serviceUrlConfig.FlareSolverrUrl, serviceUrlConfig.FlareSolverrUrlExternal);
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "FlareSolverr URL is not configured. Please update Service URL Configuration.")));
            }

            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = TimeSpan.FromSeconds(10);
            // Probe the solver's root, NOT "/health": the solver is Byparr now,
            // which has no /health endpoint (that 404/connection-fails and was
            // reported as down). Root returns 200 (FlareSolverr) or 301 -> /docs
            // (Byparr); HttpClient auto-follows the redirect, so a healthy Byparr
            // resolves to a success status. (Root never triggers a browser solve,
            // so 10s is ample even when Camoufox is cold.)
            var response = await httpClient.GetAsync($"{effectiveUrl}/", cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(true, Url: effectiveUrl)));
            }
            else
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, $"Solver returned status {response.StatusCode}")));
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "FlareSolverr health check failed - connection error");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, $"Connection failed: {ex.Message}")));
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("FlareSolverr health check timed out");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Connection timed out")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "FlareSolverr health check failed");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, ex.Message)));
        }
    }

    /// <summary>
    /// Check Redis service health
    /// Uses the injected ICacheService for proper Redis connectivity testing
    /// </summary>
    [HttpGet("redis")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<IActionResult> GetRedisHealth(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Redis health check endpoint called");

        try
        {
            var serviceUrlConfig = await _healthManager.GetServiceUrlConfigurationAsync(cancellationToken);
            if (serviceUrlConfig == null || !serviceUrlConfig.RedisEnabled)
            {
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Redis is disabled in configuration")));
            }

            // Use the effective URL for display
            var effectiveUrl = serviceUrlConfig.GetEffectiveRedisUrl();
            _logger.LogDebug("Using Redis URL: {Url}", SanitizeRedisConnectionForLogs(effectiveUrl));

            // Validate URL is not null or empty
            if (string.IsNullOrWhiteSpace(effectiveUrl))
            {
                _logger.LogWarning("Redis URL is empty. RedisUrl={Internal}, RedisUrlExternal={External}",
                    serviceUrlConfig.RedisUrl, serviceUrlConfig.RedisUrlExternal);
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, "Redis URL is not configured. Please update Service URL Configuration.")));
            }

            // If we have an injected cache service (Redis), use its health check
            // This is the preferred method as it tests actual Redis connectivity with authentication
            if (_cacheService != null)
            {
                try
                {
                    var healthStatus = await _cacheService.GetHealthAsync();
                    return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(
                        IsHealthy: healthStatus.IsHealthy,
                        ErrorMessage: healthStatus.ErrorMessage,
                        Url: SanitizeRedisConnectionForLogs(effectiveUrl),
                        IsConnected: healthStatus.IsConnected,
                        ResponseTimeMs: healthStatus.ResponseTime.TotalMilliseconds)));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Cache service health check failed, falling back to direct connection test");
                    // Fall through to fallback method
                }
            }

            // Fallback: Test Redis connection directly using StackExchange.Redis
            // Use the connection string from configuration (includes password) not the database URL
            try
            {
                // Use the full connection string from configuration which includes the password
                var connectionString = _configuration.GetConnectionString("RedisConnection");
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    _logger.LogWarning("Redis connection string not found in configuration, falling back to database URL");
                    connectionString = effectiveUrl;
                }

                _logger.LogDebug("Testing Redis connection directly using configuration connection string");

                var options = BuildRedisConfigurationOptions(connectionString);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 5000;
                options.SyncTimeout = 3000;
                options.AsyncTimeout = 3000;

                using var redis = await ConnectionMultiplexer.ConnectAsync(options);
                var database = redis.GetDatabase();

                // Test actual Redis operation with authentication
                var testKey = "health-check:" + Guid.NewGuid().ToString("N");
                var testValue = DateTime.UtcNow.Ticks.ToString();

                var setResult = await database.StringSetAsync(testKey, testValue, TimeSpan.FromSeconds(10));
                var getResult = await database.StringGetAsync(testKey);
                await database.KeyDeleteAsync(testKey);

                var isHealthy = setResult && getResult == testValue;
                var isConnected = redis.IsConnected;

                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(
                    IsHealthy: isHealthy,
                    ErrorMessage: isHealthy ? null : "Redis test operation failed",
                    Url: SanitizeRedisConnectionForLogs(effectiveUrl),
                    IsConnected: isConnected,
                    ResponseTimeMs: 0)));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Redis direct connection test failed");
                return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(
                    IsHealthy: false,
                    ErrorMessage: $"Connection failed: {ex.Message}",
                    Url: SanitizeRedisConnectionForLogs(effectiveUrl),
                    IsConnected: false)));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Redis health check failed");
            return Ok(ApiResponse<ServiceHealthResponse>.Ok(new ServiceHealthResponse(false, ex.Message)));
        }
    }

    private static string SanitizeRedisConnectionForLogs(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return input;

        // 1) Redact "password=..." (StackExchange.Redis config style)
        var redacted = System.Text.RegularExpressions.Regex.Replace(
            input,
            @"(?i)\bpassword\s*=\s*[^,\s]+",
            "password=***");

        // 2) Redact redis://user:pass@host URIs
        // Replace any userinfo section (between '//' and '@') with ':***@'
        redacted = System.Text.RegularExpressions.Regex.Replace(
            redacted,
            @"(?i)(redis(?:s)?://)([^@/]+)@",
            "$1:***@");

        return redacted;
    }

    private static ConfigurationOptions BuildRedisConfigurationOptions(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentException("Redis connection string is empty.");

        var trimmed = input.Trim();

        // Support Redis URIs (primarily used by Python clients), e.g.
        // - redis://localhost:6379
        // - redis://:password@localhost:6379
        // - redis://user:password@localhost:6379/0
        // - rediss://:password@host:6380
        if (trimmed.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(trimmed);

            if (string.IsNullOrWhiteSpace(uri.Host))
                throw new ArgumentException("Redis URI is missing host.");

            // NOTE:
            // For unknown schemes like "redis"/"rediss", Uri.Port can be -1 when no port is specified.
            // Example: new Uri("redis://localhost").Port == -1
            // Default to 6379 in that case.
            var port = uri.Port <= 0 ? 6379 : uri.Port;

            // UserInfo can be ":password" or "user:password"
            string? password = null;
            if (!string.IsNullOrWhiteSpace(uri.UserInfo))
            {
                var userInfo = uri.UserInfo;
                var colonIndex = userInfo.IndexOf(':');
                password = colonIndex >= 0 ? userInfo[(colonIndex + 1)..] : userInfo;
                if (!string.IsNullOrWhiteSpace(password))
                    password = Uri.UnescapeDataString(password);
            }

            var config = $"{uri.Host}:{port}";
            if (!string.IsNullOrWhiteSpace(password))
                config += $",password={password}";

            if (uri.Scheme.Equals("rediss", StringComparison.OrdinalIgnoreCase))
                config += ",ssl=true";

            return ConfigurationOptions.Parse(config);
        }

        // Default: StackExchange.Redis configuration format, e.g. "localhost:6379,password=..."
        return ConfigurationOptions.Parse(trimmed);
    }
}

public record ServiceHealthResponse(bool IsHealthy, string? ErrorMessage = null, string? Url = null, bool? IsConnected = null, double? ResponseTimeMs = null);
