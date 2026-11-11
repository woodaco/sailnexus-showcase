using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using SailNexus.Models.Health;
using SailNexus.Services.Configuration;
using System.Text.Json;

namespace SailNexus.Monitoring;

public interface ILlmHealthService
{
    Task<bool> IsLlmRunningAsync();
    Task<bool> IsModelAvailableAsync(string modelName);
    Task<bool> PullModelIfNeededAsync(string modelName);
    Task<LlmHealthStatus> GetHealthStatusAsync(CancellationToken cancellationToken = default);
}

public class LlmHealthService : ILlmHealthService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<LlmHealthService> _logger;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IMemoryCache _cache;
    private readonly IBootGate _bootGate;

    private static readonly TimeSpan HealthCacheTtl = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ServerPingTimeout = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ModelCheckTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Classify a server for boot-grace purposes. Managed (auto-spawned)
    /// instances use one grace key; external (BYO) servers use another.
    /// Convention from <see cref="ConfigurationSeeder"/>: managed rows have
    /// names prefixed with <c>managed:</c>.
    /// </summary>
    private static string GraceKeyFor(LlmServer server) =>
        server.Name?.StartsWith("managed:", StringComparison.OrdinalIgnoreCase) == true
            ? BootGraceKeys.ManagedLlmRuntime
            : BootGraceKeys.ExternalLlmServers;

    /// <summary>
    /// Log a probe failure at WRN or INF based on the boot-time + per-instance
    /// grace policy:
    ///
    ///   1. If the server's grace key is still in its <c>Initial</c> window
    ///      (host-wide cold-boot), downgrade WRN → INF.
    ///   2. Otherwise, for managed servers, look up the per-instance
    ///      <c>LastStartedAt</c> and check <see cref="IBootGate.IsInPerInstanceGrace"/>
    ///      — covers the "admin restarted an instance an hour after host
    ///      boot, container is now loading its GGUF for 90s" case.
    ///   3. Otherwise log at the normal WRN level.
    ///
    /// The per-instance lookup is cached for 30s so a probe flood doesn't
    /// hammer the DB.
    /// </summary>
    private void LogProbeFailure(LlmServer server, Exception ex, string template, params object?[] args)
    {
        var graceKey = GraceKeyFor(server);
        var asWarning = ShouldWarn(server, graceKey);
        if (asWarning)
        {
            _logger.LogWarning(ex, template, args);
        }
        else
        {
            _logger.LogInformation(ex,
                template + " (downgraded to INF: {GraceKey} grace window still open)",
                args.Concat(new object?[] { graceKey }).ToArray());
        }
    }

    private bool ShouldWarn(LlmServer server, string graceKey)
    {
        if (_bootGate.IsInGrace(graceKey)) return false;
        if (graceKey == BootGraceKeys.ManagedLlmRuntime)
        {
            var lastStarted = GetCachedLastStartedAt(server.Id);
            if (_bootGate.IsInPerInstanceGrace(graceKey, lastStarted)) return false;
        }
        return true;
    }

    private static string LastStartedCacheKey(int llmServerId) =>
        $"LlmHealthService:LastStartedAt:{llmServerId}";

    private DateTime? GetCachedLastStartedAt(int llmServerId)
    {
        var key = LastStartedCacheKey(llmServerId);
        if (_cache.TryGetValue<DateTime?>(key, out var cached)) return cached;

        using var scope = _serviceScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var startedAt = db.ManagedLlmInstances
            .AsNoTracking()
            .Where(i => i.LlmServerId == llmServerId)
            .Select(i => (DateTime?)i.LastStartedAt)
            .FirstOrDefault();
        _cache.Set(key, startedAt, TimeSpan.FromSeconds(30));
        return startedAt;
    }

    private static LlmHealthStatus CloneStatus(LlmHealthStatus source, DateTime? lastCheckedOverride = null)
    {
        return new LlmHealthStatus
        {
            IsHealthy = source.IsHealthy,
            Status = source.Status,
            Version = source.Version,
            LastChecked = lastCheckedOverride ?? source.LastChecked,
            ResponseTime = source.ResponseTime,
            ErrorMessage = source.ErrorMessage,
            AvailableModels = source.AvailableModels,
            LoadedModels = source.LoadedModels != null ? new List<string>(source.LoadedModels) : new List<string>(),
            Metadata = source.Metadata != null ? new Dictionary<string, object>(source.Metadata) : new Dictionary<string, object>(),
            ConfiguredModel = source.ConfiguredModel
        };
    }

    public LlmHealthService(
        HttpClient httpClient,
        ILogger<LlmHealthService> logger,
        IDatabaseConfigurationProvider configProvider,
        IServiceScopeFactory serviceScopeFactory,
        IMemoryCache cache,
        IBootGate bootGate)
    {
        _httpClient = httpClient;
        _logger = logger;
        _configProvider = configProvider;
        _serviceScopeFactory = serviceScopeFactory;
        _cache = cache;
        _bootGate = bootGate;
        _httpClient.Timeout = TimeSpan.FromSeconds(5);
    }

    /// <summary>
    /// Gets the first healthy enabled LLM server URL from the database.
    /// Returns null if no servers are configured or available.
    /// </summary>
    private async Task<string?> GetAvailableServerUrlAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var servers = await context.LlmServers
            .Where(s => s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
            .OrderBy(s => s.Priority)
            .ThenByDescending(s => s.Weight)
            .ToListAsync(cancellationToken);

        foreach (var server in servers)
        {
            if (await IsServerOnlineAsync(server, ServerPingTimeout, cancellationToken))
                return server.Url.TrimEnd('/');
        }

        // No healthy server found - return null so callers can handle the absence
        _logger.LogWarning("No healthy LLM servers found among {ServerCount} enabled server(s)", servers.Count);
        return null;
    }

    /// <summary>
    /// Gets all enabled server URLs from the database.
    /// </summary>
    private async Task<List<LlmServer>> GetAllServersAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        return await context.LlmServers
            .Where(s => s.IsEnabled)
            .OrderBy(s => s.Priority)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Check if server is online using OpenAI /v1/models endpoint (works for both LM Studio and Ollama).
    /// Falls back to Ollama /api/version if /v1/models fails.
    /// </summary>
    private static HttpRequestMessage BuildAuthedGet(string url, string? apiKey)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(apiKey))
        {
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
        }
        return req;
    }

    private async Task<bool> IsServerOnlineAsync(LlmServer server, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var baseUrl = server.Url.TrimEnd('/');

        // Try OpenAI-compatible endpoint first (universal)
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            using var req = BuildAuthedGet($"{baseUrl}/v1/models", server.ApiKey);
            var response = await _httpClient.SendAsync(req, cts.Token);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cts.Token);
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("data", out _))
                    return true;
            }
        }
        catch (OperationCanceledException ex)
        {
            LogProbeFailure(server, ex, "Timeout checking OpenAI endpoint on {ServerUrl}", baseUrl);
        }
        catch (HttpRequestException ex)
        {
            LogProbeFailure(server, ex, "HTTP error checking OpenAI endpoint on {ServerUrl}", baseUrl);
        }
        catch (JsonException ex)
        {
            LogProbeFailure(server, ex, "Invalid JSON response from OpenAI endpoint on {ServerUrl}", baseUrl);
        }
        catch (Exception ex)
        {
            LogProbeFailure(server, ex, "Unexpected error checking OpenAI endpoint on {ServerUrl}", baseUrl);
        }

        // Fall back to Ollama endpoint
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            using var req = BuildAuthedGet($"{baseUrl}/api/version", server.ApiKey);
            var response = await _httpClient.SendAsync(req, cts.Token);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cts.Token);
                using var doc = JsonDocument.Parse(content);
                // Only count as online if it has a valid "version" property (real Ollama, not LM Studio returning 200 for everything)
                if (doc.RootElement.TryGetProperty("version", out var v) && !string.IsNullOrEmpty(v.GetString()))
                    return true;
            }
        }
        catch (OperationCanceledException ex)
        {
            LogProbeFailure(server, ex, "Timeout checking Ollama endpoint on {ServerUrl}", baseUrl);
        }
        catch (HttpRequestException ex)
        {
            LogProbeFailure(server, ex, "HTTP error checking Ollama endpoint on {ServerUrl}", baseUrl);
        }
        catch (JsonException ex)
        {
            LogProbeFailure(server, ex, "Invalid JSON response from Ollama endpoint on {ServerUrl}", baseUrl);
        }
        catch (Exception ex)
        {
            LogProbeFailure(server, ex, "Unexpected error checking Ollama endpoint on {ServerUrl}", baseUrl);
        }

        return false;
    }

    /// <summary>
    /// Check if a model is available on a server.
    /// Tries OpenAI /v1/models first (checking data[].id), then Ollama /api/tags (checking models[].name).
    /// </summary>
    private async Task<bool> IsModelAvailableOnServerAsync(LlmServer server, string modelName, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var baseUrl = server.Url.TrimEnd('/');
        var lowerModel = modelName.ToLowerInvariant();
        var modelBase = lowerModel.Split(':')[0];

        // Try OpenAI-compatible endpoint first
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            using var req = BuildAuthedGet($"{baseUrl}/v1/models", server.ApiKey);
            var response = await _httpClient.SendAsync(req, cts.Token);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cts.Token);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("data", out var dataArray) && dataArray.ValueKind == JsonValueKind.Array)
                {
                    foreach (var model in dataArray.EnumerateArray())
                    {
                        if (model.TryGetProperty("id", out var idProp))
                        {
                            var id = (idProp.GetString() ?? "").ToLowerInvariant();
                            // Exact match or base name match (handles org/model format)
                            if (id == lowerModel || id.EndsWith(modelBase) || id.Contains(modelBase))
                                return true;
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException ex)
        {
            LogProbeFailure(server, ex, "Timeout checking model {ModelName} on OpenAI endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (HttpRequestException ex)
        {
            LogProbeFailure(server, ex, "HTTP error checking model {ModelName} on OpenAI endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (JsonException ex)
        {
            LogProbeFailure(server, ex, "Invalid JSON response checking model {ModelName} on OpenAI endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (Exception ex)
        {
            LogProbeFailure(server, ex, "Unexpected error checking model {ModelName} on OpenAI endpoint at {ServerUrl}", modelName, baseUrl);
        }

        // Fall back to Ollama endpoint
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            using var req = BuildAuthedGet($"{baseUrl}/api/tags", server.ApiKey);
            var response = await _httpClient.SendAsync(req, cts.Token);
            if (!response.IsSuccessStatusCode) return false;

            var json = await response.Content.ReadAsStringAsync(cts.Token);
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("models", out var models) || models.ValueKind != JsonValueKind.Array)
                return false;

            foreach (var model in models.EnumerateArray())
            {
                if (model.TryGetProperty("name", out var name))
                {
                    var modelNameValue = name.GetString();
                    if (modelNameValue != null && modelNameValue.StartsWith(modelName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
        }
        catch (OperationCanceledException ex)
        {
            LogProbeFailure(server, ex, "Timeout checking model {ModelName} on Ollama endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (HttpRequestException ex)
        {
            LogProbeFailure(server, ex, "HTTP error checking model {ModelName} on Ollama endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (JsonException ex)
        {
            LogProbeFailure(server, ex, "Invalid JSON response checking model {ModelName} on Ollama endpoint at {ServerUrl}", modelName, baseUrl);
        }
        catch (Exception ex)
        {
            LogProbeFailure(server, ex, "Unexpected error checking model {ModelName} on Ollama endpoint at {ServerUrl}", modelName, baseUrl);
        }

        return false;
    }

    public async Task<bool> IsLlmRunningAsync()
    {
        var servers = await GetAllServersAsync();
        if (servers.Count == 0)
        {
            _logger.LogWarning("No LLM servers configured");
            return false;
        }

        // Return true if ANY server is running (parallelized so one offline server doesn't add latency)
        var checks = servers.Select(s => IsServerOnlineAsync(s, ServerPingTimeout)).ToList();
        var results = await Task.WhenAll(checks);
        return results.Any(r => r);
    }

    public async Task<bool> IsModelAvailableAsync(string modelName)
    {
        var servers = await GetAllServersAsync();
        if (servers.Count == 0)
        {
            return false;
        }

        // Return true if model is available on ANY server (parallelized)
        var checks = servers.Select(s => IsModelAvailableOnServerAsync(s, modelName, ModelCheckTimeout)).ToList();
        var results = await Task.WhenAll(checks);
        return results.Any(r => r);
    }

    public async Task<bool> PullModelIfNeededAsync(string modelName)
    {
        if (await IsModelAvailableAsync(modelName))
        {
            _logger.LogInformation("Model {ModelName} is already available on at least one server", modelName);
            return true;
        }

        // Find an Ollama server to pull the model on (only Ollama supports /api/pull)
        var servers = await GetAllServersAsync();
        string? ollamaServerUrl = null;

        foreach (var server in servers)
        {
            if (await IsOllamaServerAsync(server.Url.TrimEnd('/')))
            {
                ollamaServerUrl = server.Url.TrimEnd('/');
                break;
            }
        }

        if (string.IsNullOrEmpty(ollamaServerUrl))
        {
            _logger.LogWarning("No Ollama servers available to pull model {ModelName}. Non-Ollama servers (LM Studio, vLLM) require manual model loading.", modelName);
            return false;
        }

        _logger.LogInformation("Pulling model {ModelName} on {ServerUrl}. This may take several minutes...", modelName, ollamaServerUrl);

        try
        {
            var pullRequest = new
            {
                name = modelName,
                stream = false
            };

            var json = JsonSerializer.Serialize(pullRequest);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            var response = await _httpClient.PostAsync($"{ollamaServerUrl}/api/pull", content, cts.Token);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully pulled model {ModelName} on {ServerUrl}", modelName, ollamaServerUrl);
                return true;
            }
            else
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.LogError("Failed to pull model {ModelName} on {ServerUrl}: {Error}", modelName, ollamaServerUrl, error);
                return false;
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("Timeout pulling model {ModelName} after 30 minutes", modelName);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pulling model {ModelName}", modelName);
            return false;
        }
    }

    /// <summary>
    /// Detects if a server is Ollama by checking if /api/version returns a valid Ollama response
    /// with a "version" property. LM Studio returns 200 for all endpoints but without valid Ollama format.
    /// </summary>
    private async Task<bool> IsOllamaServerAsync(string serverUrl)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var response = await _httpClient.GetAsync($"{serverUrl}/api/version", cts.Token);
            if (!response.IsSuccessStatusCode) return false;

            var content = await response.Content.ReadAsStringAsync(cts.Token);
            using var doc = JsonDocument.Parse(content);
            return doc.RootElement.TryGetProperty("version", out var v) && !string.IsNullOrEmpty(v.GetString());
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(ex, "Timeout detecting Ollama server at {ServerUrl}", serverUrl);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "HTTP error detecting Ollama server at {ServerUrl}", serverUrl);
            return false;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid JSON response detecting Ollama server at {ServerUrl}", serverUrl);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unexpected error detecting Ollama server at {ServerUrl}", serverUrl);
            return false;
        }
    }

    public async Task<LlmHealthStatus> GetHealthStatusAsync(CancellationToken cancellationToken = default)
    {
        var llmConfig = await _configProvider.GetLlmConfigurationAsync();
        var requiredModel = llmConfig.ModelName;

        // The admin UI polls this endpoint frequently; avoid hammering all configured servers on every request.
        // Cache is keyed by required model name since model availability is part of the status.
        var cacheKey = $"llm:health:{requiredModel ?? ""}";
        if (_cache.TryGetValue(cacheKey, out LlmHealthStatus? cached) && cached != null)
        {
            // IMPORTANT: Do not mutate cached instances. Return a copy with an updated timestamp for UI display.
            return CloneStatus(cached, lastCheckedOverride: DateTime.UtcNow);
        }

        var status = new LlmHealthStatus
        {
            ConfiguredModel = requiredModel,
            LastChecked = DateTime.UtcNow
        };

        var servers = await GetAllServersAsync(cancellationToken);
        if (servers.Count == 0)
        {
            status.IsHealthy = false;
            status.Status = "Error";
            status.ErrorMessage = "No LLM servers configured. Add servers via Admin > Config > LLM Servers.";
            return status;
        }

        // Check server availability in parallel so one offline server doesn't add latency.
        var totalCount = servers.Count;
        var onlineChecks = await Task.WhenAll(
            servers.Select(async s => new { Server = s, IsOnline = await IsServerOnlineAsync(s, ServerPingTimeout, cancellationToken) })
        );

        var onlineServers = onlineChecks.Where(x => x.IsOnline).Select(x => x.Server).ToList();
        var offlineServers = onlineChecks.Where(x => !x.IsOnline).Select(x => x.Server).ToList();

        var healthyCount = onlineServers.Count;
        var healthyServerNames = onlineServers.Select(s => s.Name).ToList();
        var offlineServerNames = offlineServers.Select(s => s.Name).ToList();

        status.Metadata["TotalServers"] = totalCount.ToString();
        status.Metadata["HealthyServers"] = healthyCount.ToString();
        status.Metadata["HealthyServerNames"] = string.Join(", ", healthyServerNames);

        if (healthyCount == 0)
        {
            status.IsHealthy = false;
            status.Status = "Error";
            status.ErrorMessage = $"All {totalCount} configured LLM server(s) are offline: {string.Join(", ", offlineServerNames)}";
            return status;
        }

        // Check model availability only on online servers (also parallelized)
        var isModelAvailable = true;
        if (!string.IsNullOrWhiteSpace(requiredModel))
        {
            var modelChecks = await Task.WhenAll(
                onlineServers.Select(s => IsModelAvailableOnServerAsync(s, requiredModel, ModelCheckTimeout, cancellationToken))
            );
            isModelAvailable = modelChecks.Any(r => r);
        }

        if (!isModelAvailable)
        {
            status.IsHealthy = false;
            status.Status = "Model Not Available";
            status.ErrorMessage = $"Required model {requiredModel} is not available on any server. Configure model pulling or add servers with the model.";
            status.Metadata["SuggestedAction"] = $"Pull model {requiredModel} on one or more servers";
        }
        else
        {
            status.IsHealthy = true;
            status.Status = $"{healthyCount}/{totalCount} server(s) healthy, {requiredModel} available";
        }

        // Cache a snapshot, not the same instance we return (avoids accidental external mutation of cached instance).
        _cache.Set(cacheKey, CloneStatus(status), new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = HealthCacheTtl
        });

        return status;
    }
}
