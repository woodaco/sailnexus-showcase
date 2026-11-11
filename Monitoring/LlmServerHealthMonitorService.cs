using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using static Program;

namespace SailNexus.Monitoring;

/// <summary>
/// Background service that periodically pings all enabled LLM servers
/// and updates their health status in the database. This ensures the
/// UI always shows current server health without requiring manual refresh.
/// </summary>
public class LlmServerHealthMonitorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly IMigrationReadySignal _migrationReadySignal;
    private readonly ILogger<LlmServerHealthMonitorService> _logger;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ServerTimeout = TimeSpan.FromSeconds(10);

    public LlmServerHealthMonitorService(
        IServiceProvider serviceProvider,
        IHttpClientFactory httpClientFactory,
        IHubContext<ScraperHub> hubContext,
        IMigrationReadySignal migrationReadySignal,
        ILogger<LlmServerHealthMonitorService> logger)
    {
        _serviceProvider = serviceProvider;
        _httpClientFactory = httpClientFactory;
        _hubContext = hubContext;
        _migrationReadySignal = migrationReadySignal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("LLM Server Health Monitor started (interval: {Interval}s)", CheckInterval.TotalSeconds);

        // Wait for database migrations to complete before querying tables
        try
        {
            await _migrationReadySignal.WaitAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // Wait for other startup services to complete
        await Task.Delay(InitialDelay, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAllServersAsync(stoppingToken);
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during LLM server health check cycle");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }

        _logger.LogInformation("LLM Server Health Monitor stopped");
    }

    private async Task CheckAllServersAsync(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var servers = await context.LlmServers
            .Where(s => s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
            .ToListAsync(stoppingToken);

        if (servers.Count == 0)
            return;

        // Backend is on the sailnexus-llm network alongside managed
        // llama-server containers — probe by container DNS directly.
        var tasks = servers.Select(async server =>
        {
            var result = await PingServerAsync(server.Url, server.ApiKey, stoppingToken);
            return (Server: server, result.IsHealthy, result.ResponseTimeMs, result.LoadedModels);
        });

        var results = await Task.WhenAll(tasks);

        // Update DB + push per-server health delta to the admin UI so the
        // managed LLM runtime tab reflects status without a manual refresh.
        var llmServers = scope.ServiceProvider.GetRequiredService<ILlmServerManager>();
        foreach (var r in results)
        {
            try
            {
                await llmServers.UpdateLlmServerHealthAsync(
                    r.Server.Id, r.IsHealthy, r.ResponseTimeMs, r.LoadedModels);
                try
                {
                    await _hubContext.Clients.All.SendAsync(
                        SignalRMethods.Scraper.LlmServerHealthUpdated,
                        new
                        {
                            id = r.Server.Id,
                            name = r.Server.Name,
                            healthStatus = (r.IsHealthy
                                ? LlmServerHealthStatus.Healthy
                                : LlmServerHealthStatus.Offline).ToString(),
                            lastResponseTimeMs = r.ResponseTimeMs,
                            loadedModels = r.LoadedModels,
                            lastHealthCheck = DateTime.UtcNow
                        },
                        stoppingToken);
                }
                catch (Exception broadcastEx)
                {
                    _logger.LogDebug(broadcastEx,
                        "LlmServerHealthUpdated broadcast failed for server {Name}", r.Server.Name);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to update health for server {Name}", r.Server.Name);
            }
        }
    }

    private async Task<(bool IsHealthy, double ResponseTimeMs, List<string>? LoadedModels)> PingServerAsync(
        string serverUrl, string? apiKey, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var baseUrl = serverUrl.TrimEnd('/');
        List<string>? models = null;

        HttpRequestMessage BuildProbe(string url)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(apiKey))
            {
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
            }
            return req;
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = ServerTimeout;

            // Try OpenAI-compatible /v1/models first
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(ServerTimeout);
                using var req = BuildProbe($"{baseUrl}/v1/models");
                var response = await client.SendAsync(req, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(content);
                    if (doc.RootElement.TryGetProperty("data", out var dataArray) &&
                        dataArray.ValueKind == JsonValueKind.Array)
                    {
                        models = new List<string>();
                        foreach (var model in dataArray.EnumerateArray())
                        {
                            if (model.TryGetProperty("id", out var idProp))
                                models.Add(idProp.GetString() ?? "unknown");
                        }
                        stopwatch.Stop();
                        return (true, stopwatch.Elapsed.TotalMilliseconds, models);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug(ex, "OpenAI-compatible health probe failed for server at {Url}", baseUrl); }

            // Fall back to Ollama /api/tags
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(ServerTimeout);
                using var req = BuildProbe($"{baseUrl}/api/tags");
                var response = await client.SendAsync(req, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(content);
                    if (doc.RootElement.TryGetProperty("models", out var modelsProp) &&
                        modelsProp.ValueKind == JsonValueKind.Array)
                    {
                        models = new List<string>();
                        foreach (var model in modelsProp.EnumerateArray())
                        {
                            if (model.TryGetProperty("name", out var nameProp))
                                models.Add(nameProp.GetString() ?? "unknown");
                        }
                        stopwatch.Stop();
                        return (true, stopwatch.Elapsed.TotalMilliseconds, models);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug(ex, "Ollama health probe failed for server at {Url}", baseUrl); }
        }
        catch (Exception ex) { _logger.LogDebug(ex, "Health probe failed for server at {Url}", baseUrl); }

        stopwatch.Stop();
        return (false, stopwatch.Elapsed.TotalMilliseconds, null);
    }
}
