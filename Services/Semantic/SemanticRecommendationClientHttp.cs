using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Shared transport + readiness state for the four narrow semantic
/// recommendation clients. Owns the typed <see cref="HttpClient"/>
/// (registered via <c>AddHttpClient&lt;SemanticRecommendationClientHttp&gt;("python-semantic-client", …)</c>)
/// plus the cached <see cref="LlmConfiguration"/> and the
/// <c>IsServiceReadyAsync</c> probe. The four narrow impls compose this
/// helper instead of duplicating the HttpClient + config-cache fields.
/// </summary>
public sealed class SemanticRecommendationClientHttp
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<SemanticRecommendationClientHttp> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private bool _serviceReadyLogged = false;

    private LlmConfiguration? _cachedConfig;
    private DateTime _configCacheTime = DateTime.MinValue;
    private static readonly TimeSpan ConfigCacheDuration = TimeSpan.FromMinutes(5);

    public SemanticRecommendationClientHttp(
        HttpClient httpClient,
        ILogger<SemanticRecommendationClientHttp> logger,
        IServiceDiscoveryService serviceDiscovery,
        IDatabaseConfigurationProvider configProvider)
    {
        _httpClient = httpClient;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
        _configProvider = configProvider;
    }

    public HttpClient HttpClient => _httpClient;
    public ILogger Logger => _logger;

    public async Task<LlmConfiguration> GetConfigAsync()
    {
        if (_cachedConfig != null && DateTime.UtcNow - _configCacheTime < ConfigCacheDuration)
        {
            return _cachedConfig;
        }

        try
        {
            _cachedConfig = await _configProvider.GetLlmConfigurationAsync();
            _configCacheTime = DateTime.UtcNow;
            return _cachedConfig;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            _logger.LogWarning(ex, "Failed to load LLM configuration from database (SQL error), using defaults");
            return new LlmConfiguration();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Failed to load LLM configuration (invalid state), using defaults");
            return new LlmConfiguration();
        }
    }

    public async Task<bool> IsServiceReadyAsync()
    {
        try
        {
            var isHealthy = await _serviceDiscovery.IsServiceHealthyAsync("python-llm");
            if (isHealthy && !_serviceReadyLogged)
            {
                _logger.LogInformation("Semantic recommendation service is ready");
                _serviceReadyLogged = true;
            }
            return isHealthy;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Error checking semantic service readiness: {Error}", ex.Message);
            return false;
        }
    }
}
