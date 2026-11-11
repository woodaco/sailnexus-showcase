using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Services.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Services;

public partial class LlmStartupService : IHostedService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<LlmStartupService> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IManagedLlmReadinessGate _readinessGate;
    private readonly IBootGate _bootGate;
    private CancellationTokenSource? _backgroundCts;

    // Upper bound on how long we wait for managed containers to come online
    // before we probe anyway. Long enough for a single startup pass (docker
    // pull + container start + readiness wait), short enough that operator-
    // disabled instances don't delay BYO-server checks forever.
    private static readonly TimeSpan ReadinessWaitCap = TimeSpan.FromSeconds(90);

    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OllamaDetectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PullTimeout = TimeSpan.FromMinutes(30);

    private const string OpenAiModelsPath = "/v1/models";
    private const string OllamaTagsPath = "/api/tags";
    private const string OllamaVersionPath = "/api/version";
    private const string OllamaPullPath = "/api/pull";
    private const string LatestSuffix = ":latest";
    private const string PullSuccessStatus = "success";

    [GeneratedRegex(@"[-_](?:i?q\d+(?:_[a-z0-9]+)*)$", RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex QuantSuffixRegex();

    public LlmStartupService(
        IServiceScopeFactory serviceScopeFactory,
        ILogger<LlmStartupService> logger,
        IHttpClientFactory httpClientFactory,
        IManagedLlmReadinessGate readinessGate,
        IBootGate bootGate)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _readinessGate = readinessGate;
        _bootGate = bootGate;
    }

    /// <summary>
    /// Pick the grace key for a server: managed instances cold-load GGUFs,
    /// external (BYO) servers warm up much faster but might be off-LAN.
    /// </summary>
    private static string GraceKeyFor(Models.Configuration.LlmServer server) =>
        server.Name?.StartsWith("managed:", StringComparison.OrdinalIgnoreCase) == true
            ? BootGraceKeys.ManagedLlmRuntime
            : BootGraceKeys.ExternalLlmServers;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Fire-and-forget: never block host startup on per-server model probes.
        // A dead LlmServer shouldn't delay the rest of the app coming online.
        _backgroundCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _ = Task.Run(() => RunStartupChecksAsync(_backgroundCts.Token), _backgroundCts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_backgroundCts is { } cts)
        {
            await cts.CancelAsync();
            cts.Dispose();
            _backgroundCts = null;
        }
    }

    private async Task RunStartupChecksAsync(CancellationToken cancellationToken)
    {
        // Wait for the managed LLM auto-start pass so we don't probe container
        // URLs before the containers exist. Capped so a hung AutoStart can't
        // block us indefinitely — after the cap we proceed and any managed
        // server that isn't up yet will register as "not responding" until the
        // background health monitor picks up its next cycle.
        try
        {
            await _readinessGate.FirstPassCompletedTask.WaitAsync(ReadinessWaitCap, cancellationToken);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning(
                "Managed LLM auto-start did not signal readiness within {Seconds}s — proceeding anyway",
                ReadinessWaitCap.TotalSeconds);
        }
        catch (OperationCanceledException) { return; }

        try
        {
            using var scope = _serviceScopeFactory.CreateScope();

            // Get LLM configuration from database (model settings)
            var configProvider = scope.ServiceProvider.GetRequiredService<IDatabaseConfigurationProvider>();
            var llmConfig = await configProvider.GetLlmConfigurationAsync();

            // Get configured LLM servers WITH their per-model configs so the
            // fallback "use global default model" branch below only fires for
            // legacy BYO rows that genuinely have no configs — not for managed
            // rows whose configs simply weren't eager-loaded.
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var servers = await context.LlmServers
                .Include(s => s.ModelConfigs)
                .Where(s => s.IsEnabled)
                .OrderBy(s => s.Priority)
                .ToListAsync(cancellationToken);

            if (servers.Count == 0)
            {
                _logger.LogWarning("No LLM servers configured. Add servers via Admin > Config > LLM Servers.");
                return;
            }

            _logger.LogInformation("Found {Count} enabled LLM server(s)", servers.Count);

            if (!llmConfig.AutoDownloadModels)
            {
                _logger.LogInformation("LLM model auto-pull is disabled (AutoDownloadModels=false in database config)");
                return;
            }

            // Check all servers in PARALLEL. Each server's own ModelConfigs
            // drive the availability check — NOT the global llmConfig.ModelName.
            // Checking Qwen on a nomic-embed server is nonsense and clutters
            // the boot log. Fall back to the global name only when a server
            // has zero per-model configs (legacy BYO rows).
            var checkTasks = servers.Select(async server =>
            {
                _logger.LogInformation("Checking LLM server {Name} at {Url}...", server.Name, server.Url);

                var isRunning = await CheckServerRunningAsync(server.Url, server.ApiKey, cancellationToken);
                if (!isRunning)
                {
                    // During the cold-boot grace window, "not responding" is
                    // expected — managed containers are still cold-loading
                    // their GGUFs, external servers may not have responded
                    // to the first probe yet. Downgrade to INF so the WRN
                    // feed stays clean. After the window closes (or for the
                    // post-boot health-monitor cycle picked up by
                    // LlmServerHealthMonitorService) the row turns Offline
                    // and a real WRN fires there.
                    var graceKey = GraceKeyFor(server);
                    if (_bootGate.ShouldLogAsWarning(graceKey))
                    {
                        _logger.LogWarning("LLM server {Name} at {Url} is not responding", server.Name, server.Url);
                    }
                    else
                    {
                        _logger.LogInformation(
                            "LLM server {Name} at {Url} is not responding yet ({GraceKey} grace open, downgraded)",
                            server.Name, server.Url, graceKey);
                    }
                    return;
                }

                var serverModels = server.ModelConfigs?
                    .Where(mc => mc.IsEnabled && !string.IsNullOrWhiteSpace(mc.ModelName))
                    .Select(mc => mc.ModelName!)
                    .ToList()
                    ?? new List<string>();
                if (serverModels.Count == 0 && !string.IsNullOrWhiteSpace(llmConfig.ModelName))
                {
                    serverModels.Add(llmConfig.ModelName);
                }
                if (serverModels.Count == 0)
                {
                    _logger.LogInformation(
                        "Server {Name} has no model configs and no global default — skipping availability check",
                        server.Name);
                    return;
                }

                foreach (var modelName in serverModels)
                {
                    var modelAvailable = await CheckModelAvailableAsync(
                        server.Url, server.ApiKey, modelName, cancellationToken);
                    if (modelAvailable)
                    {
                        _logger.LogInformation(
                            "Model {Model} is available on server {Name}", modelName, server.Name);
                        continue;
                    }

                    // Only attempt pull on Ollama servers (which support /api/pull).
                    if (await IsOllamaServerAsync(server.Url, cancellationToken))
                    {
                        _logger.LogInformation(
                            "Model {Model} not found on {Name}. Pulling model...", modelName, server.Name);
                        var success = await PullModelAsync(
                            server.Url, server.ApiKey, modelName, cancellationToken);
                        if (success)
                        {
                            _logger.LogInformation(
                                "Pulled and verified model {Model} on server {Name}", modelName, server.Name);
                        }
                        else
                        {
                            _logger.LogError(
                                "Failed to pull/verify model {Model} on server {Name} — routing will fail " +
                                "for requests targeting this model. Check the per-server ModelTag / model_configs " +
                                "entry or disable this server.",
                                modelName, server.Name);
                        }
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Model {Model} NOT found on {Name} (non-Ollama server, no auto-pull) — " +
                            "router requests for this model will fail",
                            modelName, server.Name);
                    }
                }
            }).ToList();

            await Task.WhenAll(checkTasks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during LLM startup check. Database configuration may not be available yet.");
        }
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

    private async Task<bool> CheckServerRunningAsync(string serverUrl, string? apiKey, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient();
        httpClient.Timeout = ProbeTimeout;
        var baseUrl = serverUrl.TrimEnd('/');

        // Try OpenAI-compatible endpoint first (works for both LM Studio and Ollama)
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}{OpenAiModelsPath}", apiKey);
            var response = await httpClient.SendAsync(req, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("data", out _))
                    return true;
            }
        }
        catch (Exception ex) { _logger.LogDebug(ex, "OpenAI-compatible endpoint not available at {Url}, trying Ollama", baseUrl); }

        // Fall back to Ollama endpoint
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}{OllamaTagsPath}", apiKey);
            var response = await httpClient.SendAsync(req, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("models", out _))
                    return true;
            }
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Server at {Url} is not reachable", baseUrl); }

        return false;
    }

    private async Task<bool> CheckModelAvailableAsync(string serverUrl, string? apiKey, string modelName, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient();
        httpClient.Timeout = ProbeTimeout;
        var baseUrl = serverUrl.TrimEnd('/');

        // Try OpenAI-compatible endpoint first
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}{OpenAiModelsPath}", apiKey);
            var response = await httpClient.SendAsync(req, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("data", out var dataArray) && dataArray.ValueKind == JsonValueKind.Array)
                {
                    foreach (var model in dataArray.EnumerateArray())
                    {
                        if (model.TryGetProperty("id", out var idProp))
                        {
                            var modelId = idProp.GetString() ?? "";
                            if (ModelNameMatches(modelId, modelName))
                                return true;
                        }
                    }
                }
            }
        }
        catch (Exception ex) { _logger.LogDebug(ex, "OpenAI-compatible models endpoint not available at {Url}", baseUrl); }

        // Fall back to Ollama endpoint
        try
        {
            using var req = BuildAuthedGet($"{baseUrl}{OllamaTagsPath}", apiKey);
            var response = await httpClient.SendAsync(req, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.TryGetProperty("models", out var modelsArray) && modelsArray.ValueKind == JsonValueKind.Array)
                {
                    foreach (var model in modelsArray.EnumerateArray())
                    {
                        if (model.TryGetProperty("name", out var nameProp))
                        {
                            var name = nameProp.GetString() ?? "";
                            if (ModelNameMatches(name, modelName))
                                return true;
                        }
                    }
                }
            }
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Ollama tags endpoint not available at {Url}", baseUrl); }

        return false;
    }

    /// <summary>
    /// Detects if a server is Ollama by checking if /api/version returns a valid Ollama response.
    /// LM Studio returns 200 for all endpoints but doesn't return a valid "version" property.
    /// </summary>
    private async Task<bool> IsOllamaServerAsync(string serverUrl, CancellationToken cancellationToken)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = OllamaDetectTimeout;
            var response = await httpClient.GetAsync($"{serverUrl.TrimEnd('/')}{OllamaVersionPath}", cancellationToken);
            if (!response.IsSuccessStatusCode) return false;

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(content);
            // Ollama returns {"version": "0.x.x"} - LM Studio returns generic 200
            return doc.RootElement.TryGetProperty("version", out var versionProp) &&
                   !string.IsNullOrEmpty(versionProp.GetString());
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> PullModelAsync(string serverUrl, string? apiKey, string modelName, CancellationToken cancellationToken)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            httpClient.Timeout = PullTimeout;
            var request = new { name = modelName, stream = true };
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var pullReq = new HttpRequestMessage(HttpMethod.Post, $"{serverUrl.TrimEnd('/')}{OllamaPullPath}") { Content = content };
            if (!string.IsNullOrEmpty(apiKey))
            {
                pullReq.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            }
            using var response = await httpClient.SendAsync(
                pullReq,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Pull for {Model} returned HTTP {Status}", modelName, response.StatusCode);
                return false;
            }

            string? lastStatus = null;
            string? errorMessage = null;
            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new System.IO.StreamReader(stream);

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    if (doc.RootElement.TryGetProperty("error", out var errEl))
                    {
                        errorMessage = errEl.GetString();
                        break;
                    }
                    if (doc.RootElement.TryGetProperty("status", out var statusEl))
                    {
                        lastStatus = statusEl.GetString();
                    }
                }
                catch (JsonException)
                {
                // Non-JSON line from pull stream, skip
                }
            }

            if (errorMessage is not null)
            {
                _logger.LogWarning("Ollama rejected pull for {Model}: {Error}", modelName, errorMessage);
                return false;
            }

            if (!string.Equals(lastStatus, PullSuccessStatus, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Pull stream for {Model} ended without success status (last: {Status})",
                    modelName, lastStatus ?? "<none>");
                return false;
            }

            var verified = await CheckModelAvailableAsync(serverUrl, apiKey, modelName, cancellationToken);
            if (!verified)
            {
                _logger.LogWarning(
                    "Pull reported success but model {Model} is still not in server's model list at {Url}",
                    modelName, serverUrl);
            }
            return verified;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error pulling model {Model} from {Url}", modelName, serverUrl);
            return false;
        }
    }

    /// <summary>
    /// Flexible model name matching that handles different naming conventions:
    /// - Config: "Qwen3.5-9B-Q4_K_M" vs Ollama: "qwen3.5:9b"
    /// - Config: "nomic-embed-text" vs Ollama: "nomic-embed-text:latest"
    /// - LM Studio/OpenAI: "qwen/qwen3.5-9b" vs Ollama: "qwen3.5:9b"
    /// </summary>
    private static bool ModelNameMatches(string serverModelName, string configuredModelName)
    {
        if (string.IsNullOrEmpty(serverModelName) || string.IsNullOrEmpty(configuredModelName))
            return false;

        // Exact match (case-insensitive)
        if (serverModelName.Equals(configuredModelName, StringComparison.OrdinalIgnoreCase))
            return true;

        // Normalize both names for comparison
        var normServer = NormalizeModelName(serverModelName);
        var normConfig = NormalizeModelName(configuredModelName);

        if (normServer == normConfig)
            return true;

        // LM Studio uses "org/model" format - check if the model part matches
        // e.g. "qwen/qwen3.5-9b" should match "qwen3.5:9b"
        var serverBase = serverModelName.Split(':')[0].ToLowerInvariant();
        if (serverBase.Contains('/'))
        {
            var modelPart = serverBase.Split('/').Last();
            var normalizedModelPart = modelPart.Replace("-", "").Replace(".", "");
            var normalizedConfig = configuredModelName.Split(':')[0].ToLowerInvariant().Replace("-", "").Replace(".", "");
            if (normalizedModelPart == normalizedConfig)
                return true;
        }

        return false;
    }

    private static string NormalizeModelName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "";

        name = name.Trim().ToLowerInvariant();

        // Strip ":latest" suffix
        if (name.EndsWith(LatestSuffix))
            name = name[..^LatestSuffix.Length];

        // Strip org prefix (e.g. "qwen/qwen3.5-9b" -> "qwen3.5-9b")
        var slashIdx = name.LastIndexOf('/');
        if (slashIdx >= 0)
            name = name[(slashIdx + 1)..];

        // Normalize Ollama tag separator: "qwen3.5:9b" -> "qwen3.5-9b"
        name = name.Replace(':', '-');

        // Strip GGUF quantization suffixes (e.g. "-q4_k_m", "-q5_k_s", "-iq4_xs")
        name = QuantSuffixRegex().Replace(name, "");

        return name;
    }
}
