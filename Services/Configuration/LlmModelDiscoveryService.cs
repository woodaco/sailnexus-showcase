using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Implements <see cref="ILlmModelDiscoveryService"/> — discovers models
/// across the configured LLM-server pool by racing Ollama and OpenAI-
/// compatible probes and merging the result with the user-configured
/// capability flags persisted on <c>LlmServerModelConfig</c>.
/// </summary>
public sealed class LlmModelDiscoveryService : ILlmModelDiscoveryService
{
    private const int DiscoveryTimeoutSeconds = 10;

    private readonly SailboatNexusContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<LlmModelDiscoveryService> _logger;

    public LlmModelDiscoveryService(
        SailboatNexusContext context,
        IHttpClientFactory httpClientFactory,
        ILogger<LlmModelDiscoveryService> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<List<DiscoveredModel>> DiscoverModelsAsync(CancellationToken ct = default)
    {
        var servers = await _context.LlmServers
            .Where(s => s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
            .ToListAsync(ct);

        if (servers.Count == 0)
        {
            _logger.LogWarning("No enabled LLM servers found");
            return new List<DiscoveredModel>();
        }

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(DiscoveryTimeoutSeconds);

        var allModels = new List<DiscoveredModel>();

        // Probe all servers in parallel to avoid sequential 10s timeouts per unreachable server
        var tasks = servers.Select(async server =>
        {
            try
            {
                return await DiscoverModelsFromServerAsync(client, server, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error discovering models on server {ServerName} ({Url})",
                    server.Name, server.Url);
                return null;
            }
        }).ToList();

        var results = await Task.WhenAll(tasks);
        foreach (var result in results)
        {
            if (result != null)
                allModels.AddRange(result);
        }

        // Merge user-configured model types from LlmServerModelConfig.
        // The name-based ClassifyModel heuristic misses models the user has manually
        // tagged with capabilities (e.g. a vision model whose name doesn't contain "vision").
        if (allModels.Count > 0)
        {
            var serverIds = allModels.Select(m => m.ServerId).Distinct().ToList();
            var storedConfigs = await _context.LlmServerModelConfigs
                .Where(c => c.IsEnabled && serverIds.Contains(c.ServerId))
                .ToListAsync(ct);

            // Build lookup: (serverId, modelName) → configured ModelType flags
            var configLookup = storedConfigs
                .GroupBy(c => (c.ServerId, c.ModelName.ToLowerInvariant()))
                .ToDictionary(
                    g => g.Key,
                    g => g.Aggregate(LlmModelType.Unknown, (acc, c) => acc | c.ModelType));

            foreach (var model in allModels)
            {
                var key = (model.ServerId, model.Name.ToLowerInvariant());
                if (configLookup.TryGetValue(key, out var configuredType) && configuredType != LlmModelType.Unknown)
                {
                    // Union the name-heuristic type with the user-configured type
                    model.DetectedType |= (LlmModelTypeDetected)(int)configuredType;
                }
            }
        }

        // If no live servers responded, fall back to DB-stored model configs
        if (allModels.Count == 0)
        {
            _logger.LogDebug("No live servers responded, falling back to DB-stored model configs");
            var storedConfigs = await _context.LlmServerModelConfigs
                .Include(c => c.Server)
                .Where(c => c.IsEnabled && c.Server.IsEnabled)
                .ToListAsync(ct);

            foreach (var config in storedConfigs)
            {
                allModels.Add(new DiscoveredModel
                {
                    Name = config.ModelName,
                    ServerName = config.Server.Name,
                    ServerUrl = config.Server.Url,
                    ServerId = config.ServerId,
                    DetectedType = (LlmModelTypeDetected)(int)config.ModelType,
                    SizeBytes = 0
                });
            }

            if (allModels.Count > 0)
                _logger.LogInformation("Loaded {Count} models from DB cache (servers offline)", allModels.Count);
        }

        return allModels;
    }

    public async Task<List<DiscoveredModel>?> DiscoverModelsFromServerAsync(
        HttpClient client, LlmServer server, CancellationToken ct)
    {
        var baseUrl = server.Url.TrimEnd('/');

        // Race Ollama and OpenAI probes in parallel — a single server can't
        // be both, so one will short-circuit fast while the other blocks on
        // DNS or timeout. Sequential probes wasted up to 2× HttpClient.Timeout
        // per unreachable server and stacked into 30+ second refresh cycles.
        var ollamaTask = TryDiscoverViaOllamaAsync(client, server, baseUrl, ct);
        var openAiTask = TryDiscoverViaOpenAIAsync(client, server, baseUrl, ct);
        await Task.WhenAll(ollamaTask, openAiTask).ConfigureAwait(false);

        var ollamaModels = await ollamaTask.ConfigureAwait(false);
        var openAiModels = await openAiTask.ConfigureAwait(false);

        if (ollamaModels is null && openAiModels is null)
            return null; // Server unreachable

        var allModels = new List<DiscoveredModel>(ollamaModels ?? (IEnumerable<DiscoveredModel>)[]);
        if (openAiModels is not null)
        {
            var existingNames = new HashSet<string>(allModels.Select(m => m.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var model in openAiModels)
            {
                if (!existingNames.Contains(model.Name))
                    allModels.Add(model);
            }
        }

        return allModels;
    }

    private static HttpRequestMessage BuildAuthedGet(string url, string? apiKey)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrEmpty(apiKey))
        {
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
        }
        return req;
    }

    private async Task<List<DiscoveredModel>?> TryDiscoverViaOllamaAsync(
        HttpClient client, LlmServer server, string baseUrl, CancellationToken ct)
    {
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}/api/tags", server.ApiKey);
            var response = await client.SendAsync(req, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(content);

            if (!doc.RootElement.TryGetProperty("models", out var modelsArray) ||
                modelsArray.ValueKind != JsonValueKind.Array)
                return new List<DiscoveredModel>();

            var models = new List<DiscoveredModel>();

            foreach (var modelElement in modelsArray.EnumerateArray())
            {
                var modelName = modelElement.TryGetProperty("name", out var nameProp)
                    ? nameProp.GetString() ?? ""
                    : "";

                if (string.IsNullOrEmpty(modelName))
                    continue;

                var model = new DiscoveredModel
                {
                    Name = modelName,
                    ServerName = server.Name,
                    ServerUrl = server.Url,
                    ServerId = server.Id,
                    DetectedType = LlmModelClassifier.ClassifyModel(modelName),
                    SizeBytes = modelElement.TryGetProperty("size", out var sizeProp)
                        ? sizeProp.GetInt64()
                        : 0
                };

                if (modelElement.TryGetProperty("details", out var details))
                {
                    model.Family = details.TryGetProperty("family", out var familyProp)
                        ? familyProp.GetString()
                        : null;
                    model.ParameterSize = details.TryGetProperty("parameter_size", out var paramProp)
                        ? paramProp.GetString()
                        : null;
                }

                models.Add(model);
                _logger.LogDebug("Discovered model: {Model} on {Server} (type: {Type}, source: Ollama)",
                    modelName, server.Name, model.DetectedType);
            }

            return models;
        }
        catch (TaskCanceledException) { return null; }
        catch (HttpRequestException) { return null; }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Ollama /api/tags not available on {Server}", server.Name);
            return null;
        }
    }

    private async Task<List<DiscoveredModel>?> TryDiscoverViaOpenAIAsync(
        HttpClient client, LlmServer server, string baseUrl, CancellationToken ct)
    {
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}/v1/models", server.ApiKey);
            var response = await client.SendAsync(req, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(content);

            if (!doc.RootElement.TryGetProperty("data", out var dataArray) ||
                dataArray.ValueKind != JsonValueKind.Array)
                return new List<DiscoveredModel>();

            var models = new List<DiscoveredModel>();

            foreach (var modelElement in dataArray.EnumerateArray())
            {
                var modelId = modelElement.TryGetProperty("id", out var idProp)
                    ? idProp.GetString() ?? ""
                    : "";

                if (string.IsNullOrEmpty(modelId))
                    continue;

                // Skip llama-swap placeholder / template configs. llama.cpp
                // server returns every preset in its config file through
                // ``/v1/models``, including a synthetic ``[default]`` entry
                // that has no ``--model`` argument — it's a fallback for
                // kwargs inheritance, not a real loadable model. Registering
                // it pollutes the server's Model Configuration list and
                // causes confusing "default" entries in the admin UI.
                if (IsLlamaSwapRouterStubEntry(modelId, modelElement))
                {
                    _logger.LogDebug("Skipping llama-swap placeholder '{Model}' on {Server}",
                        modelId, server.Name);
                    continue;
                }

                var model = new DiscoveredModel
                {
                    Name = modelId,
                    ServerName = server.Name,
                    ServerUrl = server.Url,
                    ServerId = server.Id,
                    DetectedType = LlmModelClassifier.ClassifyModel(modelId),
                    SizeBytes = 0
                };

                models.Add(model);
                _logger.LogDebug("Discovered model: {Model} on {Server} (type: {Type}, source: OpenAI-compatible)",
                    modelId, server.Name, model.DetectedType);
            }

            return models;
        }
        catch (TaskCanceledException) { return null; }
        catch (HttpRequestException) { return null; }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "OpenAI-compatible /v1/models not available on {Server}", server.Name);
            return null;
        }
    }

    /// <summary>
    /// Returns true for llama-swap placeholder entries that ``/v1/models``
    /// returns but that aren't real loadable models.
    ///
    /// llama-swap's config file can define a ``[default]`` section that
    /// sets shared kwargs (n-gpu-layers, threads, cache-type, etc.)
    /// inherited by other presets. It shows up in ``/v1/models`` with
    /// ``id: "default"`` and a ``status.args`` array that lacks ``--model``
    /// — pointing this at a chat completion would 404 because llama.cpp
    /// has no gguf to load.
    ///
    /// Filter on two signals so we catch both the conventional
    /// ``"default"`` name and any custom router-stub preset the operator
    /// set up without a ``--model`` arg. These are llama-swap's own
    /// router shell entries, not real loadable models.
    /// </summary>
    private static bool IsLlamaSwapRouterStubEntry(string modelId, JsonElement modelElement)
    {
        if (string.Equals(modelId, "default", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!modelElement.TryGetProperty("status", out var status) ||
            status.ValueKind != JsonValueKind.Object)
            return false;
        if (!status.TryGetProperty("args", out var args) ||
            args.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var arg in args.EnumerateArray())
        {
            if (arg.ValueKind == JsonValueKind.String &&
                string.Equals(arg.GetString(), "--model", StringComparison.Ordinal))
            {
                return false; // has --model → real loadable model
            }
        }
        return true; // llama.cpp/llama-swap entry with no model file
    }
}
