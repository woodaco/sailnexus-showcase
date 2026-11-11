using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

public sealed class LlmServerRegistrationService : ILlmServerRegistrationService
{
    private const int ServerTestTimeoutSeconds = 30;

    private readonly SailboatNexusContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILlmModelDiscoveryService _discovery;
    private readonly ILlmServerModelConfigSync _sync;
    private readonly IBootGate _bootGate;
    private readonly ILogger<LlmServerRegistrationService> _logger;

    public LlmServerRegistrationService(
        SailboatNexusContext context,
        IHttpClientFactory httpClientFactory,
        ILlmModelDiscoveryService discovery,
        ILlmServerModelConfigSync sync,
        IBootGate bootGate,
        ILogger<LlmServerRegistrationService> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _discovery = discovery;
        _sync = sync;
        _bootGate = bootGate;
        _logger = logger;
    }

    public async Task<ServerModelRegistrationResult> TestServersAndRegisterModelsAsync(CancellationToken ct = default)
    {
        var result = new ServerModelRegistrationResult();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var servers = await _context.LlmServers
                .Where(s => s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
                .ToListAsync(ct);

            if (servers.Count == 0)
            {
                result.Success = true;
                result.Message = "No enabled LLM servers configured";
                _logger.LogInformation("No enabled LLM servers to test");
                return result;
            }

            result.TotalServers = servers.Count;
            _logger.LogInformation("Testing {Count} LLM server(s) for connectivity and model discovery", servers.Count);

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(ServerTestTimeoutSeconds);

            var allDiscoveredModels = new List<DiscoveredModel>();

            // Probe all servers in PARALLEL to avoid sequential 30s timeouts per unreachable server.
            // HTTP calls are thread-safe; DbContext updates are done sequentially after all probes complete.
            var probeResults = await Task.WhenAll(servers.Select(async server =>
            {
                var serverStopwatch = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var discovered = await _discovery.DiscoverModelsFromServerAsync(client, server, ct);
                    serverStopwatch.Stop();
                    return (Server: server, Models: discovered, ElapsedMs: serverStopwatch.ElapsedMilliseconds, Error: (Exception?)null);
                }
                catch (Exception ex)
                {
                    serverStopwatch.Stop();
                    return (Server: server, Models: (List<DiscoveredModel>?)null, ElapsedMs: serverStopwatch.ElapsedMilliseconds, Error: ex);
                }
            }));

            // Process results sequentially (DbContext is not thread-safe)
            foreach (var probe in probeResults)
            {
                var server = probe.Server;
                var detail = new ServerRegistrationDetail
                {
                    ServerId = server.Id,
                    ServerName = server.Name,
                    ServerUrl = server.Url,
                    ResponseTimeMs = probe.ElapsedMs
                };

                if (probe.Error != null)
                {
                    if (probe.Error is TaskCanceledException)
                    {
                        MarkServerFailed(server, detail, result, LlmServerHealthStatus.Offline,
                            $"Connection timed out ({probe.ElapsedMs}ms)");
                    }
                    else if (probe.Error is HttpRequestException)
                    {
                        MarkServerFailed(server, detail, result, LlmServerHealthStatus.Offline, probe.Error.Message);
                    }
                    else
                    {
                        MarkServerFailed(server, detail, result, LlmServerHealthStatus.Unhealthy, probe.Error.Message);
                        var graceKey = GraceKeyFor(server);
                        if (_bootGate.ShouldLogAsWarning(graceKey))
                        {
                            _logger.LogWarning(probe.Error, "Server '{ServerName}' ({Url}) test failed with unexpected error",
                                server.Name, server.Url);
                        }
                        else
                        {
                            _logger.LogInformation(probe.Error,
                                "Server '{ServerName}' ({Url}) test failed during {GraceKey} grace — downgraded",
                                server.Name, server.Url, graceKey);
                        }
                    }
                }
                else if (probe.Models == null)
                {
                    // null = server unreachable
                    MarkServerUnreachable(server, detail, result, "Server did not respond to any known API endpoints");
                }
                else if (probe.Models.Count == 0)
                {
                    // Empty = reachable but no models
                    detail.IsReachable = true;
                    result.ReachableServers++;
                    detail.ErrorMessage = "Server is reachable but no models are loaded";

                    server.HealthStatus = LlmServerHealthStatus.Healthy;
                    server.LastHealthCheck = DateTime.UtcNow;
                    server.LastResponseTimeMs = detail.ResponseTimeMs;
                    server.ConsecutiveFailures = 0;
                    server.LoadedModels = "";
                    server.UpdatedAt = DateTime.UtcNow;

                    var graceKey = GraceKeyFor(server);
                    if (_bootGate.ShouldLogAsWarning(graceKey))
                    {
                        _logger.LogWarning("Server '{ServerName}' ({Url}) is reachable but returned no models",
                            server.Name, server.Url);
                    }
                    else
                    {
                        // Managed instance just started — its GGUF is loading,
                        // the /v1/models endpoint hasn't yet populated. INF +
                        // grace-key annotation so the operator can see why.
                        _logger.LogInformation(
                            "Server '{ServerName}' ({Url}) reachable but no models yet ({GraceKey} grace open, downgraded)",
                            server.Name, server.Url, graceKey);
                    }
                }
                else
                {
                    // Models found
                    detail.IsReachable = true;
                    result.ReachableServers++;

                    foreach (var model in probe.Models)
                    {
                        detail.ModelsFound.Add(model.Name);
                        allDiscoveredModels.Add(model);
                    }

                    server.HealthStatus = LlmServerHealthStatus.Healthy;
                    server.LastHealthCheck = DateTime.UtcNow;
                    server.LastResponseTimeMs = detail.ResponseTimeMs;
                    server.ConsecutiveFailures = 0;
                    server.LoadedModels = string.Join(",", detail.ModelsFound);
                    server.UpdatedAt = DateTime.UtcNow;

                    _logger.LogInformation(
                        "Server '{ServerName}' ({Url}) is healthy - found {ModelCount} model(s) in {ResponseTime}ms",
                        server.Name, server.Url, detail.ModelsFound.Count, detail.ResponseTimeMs);
                }

                result.ServerDetails.Add(detail);
            }

            await _context.SaveChangesAsync(ct);

            // Sync discovered models to LlmServerModelConfig table
            result.TotalModelsDiscovered = allDiscoveredModels.Count;

            if (allDiscoveredModels.Count > 0)
            {
                var syncResult = await _sync.SyncAsync(allDiscoveredModels, ct);
                result.ModelsRegistered = syncResult.TotalAdded;

                foreach (var detail in result.ServerDetails)
                {
                    if (syncResult.PerServer.TryGetValue(detail.ServerId, out var changes))
                        detail.ModelsRegistered = changes.Added;
                }

                // NOTE: Embedding dimension for the configured model is detected by
                // LlmModelAutoConfigurator. We intentionally skip dimension probing for
                // non-configured embedding models during bulk discovery because sending
                // an embedding request forces the server (LM Studio, Ollama) to load the
                // model into VRAM, which is expensive and disruptive — especially when
                // the user wants a different model loaded.
            }

            stopwatch.Stop();

            result.Success = result.ReachableServers > 0 || result.TotalServers == 0;
            result.Message = result.ReachableServers == result.TotalServers
                ? $"All {result.TotalServers} server(s) healthy, {result.TotalModelsDiscovered} model(s) discovered, {result.ModelsRegistered} registered"
                : $"{result.ReachableServers}/{result.TotalServers} server(s) reachable, {result.TotalModelsDiscovered} model(s) discovered, {result.ModelsRegistered} registered";

            _logger.LogInformation(
                "LLM server testing complete in {ElapsedMs}ms: {Message}",
                stopwatch.ElapsedMilliseconds, result.Message);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during LLM server testing and model registration");
            result.Success = false;
            result.Message = $"Server testing failed: {ex.Message}";
            return result;
        }
    }

    /// <summary>
    /// Pick the grace key for a server: managed (auto-spawned) instances vs
    /// external (BYO) endpoints. Matches the convention from
    /// <see cref="Data.Seeders.ConfigurationSeeder"/>.
    /// </summary>
    private static string GraceKeyFor(LlmServer server) =>
        server.Name?.StartsWith("managed:", StringComparison.OrdinalIgnoreCase) == true
            ? BootGraceKeys.ManagedLlmRuntime
            : BootGraceKeys.ExternalLlmServers;

    private static void MarkServerUnreachable(LlmServer server, ServerRegistrationDetail detail,
        ServerModelRegistrationResult result, string message)
    {
        detail.IsReachable = false;
        detail.ErrorMessage = message;
        result.UnreachableServers++;

        server.HealthStatus = LlmServerHealthStatus.Unhealthy;
        server.LastHealthCheck = DateTime.UtcNow;
        server.ConsecutiveFailures++;
        server.UpdatedAt = DateTime.UtcNow;
    }

    private static void MarkServerFailed(LlmServer server, ServerRegistrationDetail detail,
        ServerModelRegistrationResult result, LlmServerHealthStatus status, string errorMessage)
    {
        detail.IsReachable = false;
        detail.ErrorMessage = errorMessage;
        result.UnreachableServers++;

        server.HealthStatus = status;
        server.LastHealthCheck = DateTime.UtcNow;
        server.ConsecutiveFailures++;
        server.UpdatedAt = DateTime.UtcNow;
    }
}
