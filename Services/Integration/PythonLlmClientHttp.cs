using Microsoft.Extensions.Options;
using SailNexus.DTOs.Llm;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Services.Integration;

/// <summary>
/// Shared HTTP + readiness + configuration helper used by the four narrow
/// Python-LLM client implementations (LlmGenerationClient,
/// LlmMarketAndValueClient, LlmSearchAndExtractClient, LlmRouterClient).
/// Owns the typed HttpClient registered via AddHttpClient&lt;...&gt; so the
/// existing "python-llm-client" name + PythonScraperAuthHandler pipeline
/// + Polly handlers are preserved verbatim after T-0688 killed the god
/// PythonLlmClient partial.
///
/// Scoped lifetime — caches the database-backed LlmConfiguration for 5
/// minutes and the "service is ready" log-once latch so the narrow impls
/// (which share this helper instance per request scope) don't flood logs.
/// </summary>
public sealed class PythonLlmClientHttp
{
    private static readonly TimeSpan ConfigCacheDuration = TimeSpan.FromMinutes(5);

    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<PythonLlmClientHttp> _logger;

    private LlmConfiguration? _cachedConfig;
    private DateTime _configCacheTime = DateTime.MinValue;
    private bool _llmReadyLogged;

    public HttpClient HttpClient { get; }

    public PythonLlmClientHttp(
        HttpClient httpClient,
        ILogger<PythonLlmClientHttp> logger,
        IOptions<PythonScraperServiceOptions> options,
        IServiceDiscoveryService serviceDiscovery,
        IDatabaseConfigurationProvider configProvider)
    {
        HttpClient = httpClient;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
        _configProvider = configProvider;
        // Note: API key is added by PythonScraperAuthHandler in the HttpClient pipeline.
        // Do NOT add it here to avoid duplicate headers.
        _ = options; // kept for API parity with prior ctor; PythonScraperAuthHandler reads options directly
    }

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
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load LLM configuration from database, using defaults");
            return new LlmConfiguration(); // Returns defaults
        }
    }

    public async Task<bool> IsLlmServiceReadyAsync()
    {
        try
        {
            var isHealthy = await _serviceDiscovery.IsServiceHealthyAsync("python-llm");
            if (isHealthy && !_llmReadyLogged)
            {
                _logger.LogInformation("✅ Python LLM service is now ready and accepting requests");
                _llmReadyLogged = true;
            }
            return isHealthy;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Error checking LLM service readiness: {Error}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Build an HTTP request to the Python router. Adds router-envelope
    /// headers (capability, priority, deadline) so the router can apply
    /// capability-based worker filtering and priority-queue ordering.
    /// The X-API-Key header is appended by PythonScraperAuthHandler.
    /// </summary>
    public HttpRequestMessage CreateRequestWithAuth(
        HttpMethod method,
        string url,
        HttpContent? content = null,
        LlmCapability capability = LlmCapability.TextGeneration,
        RequestPriority priority = RequestPriority.Batch,
        int deadlineMs = 0)
    {
        var request = new HttpRequestMessage(method, url);
        if (content != null)
        {
            request.Content = content;
        }
        request.Headers.TryAddWithoutValidation("X-Llm-Capability", capability.ToString());
        request.Headers.TryAddWithoutValidation("X-Llm-Priority", priority.ToString());
        if (deadlineMs > 0)
        {
            request.Headers.TryAddWithoutValidation("X-Llm-Deadline-Ms", deadlineMs.ToString());
        }
        return request;
    }
}

public class PythonScraperServiceOptions
{
    public string BaseUrl { get; set; } = "http://python-scraper:8001";
    public string ApiKey { get; set; } = string.Empty;
}
