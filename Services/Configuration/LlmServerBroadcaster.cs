using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Controllers.Configuration;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <inheritdoc />
public class LlmServerBroadcaster : ILlmServerBroadcaster
{
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILlmServerManager _llmServers;
    private readonly ILogger<LlmServerBroadcaster> _logger;

    public LlmServerBroadcaster(
        IHubContext<ScraperHub> hubContext,
        ILlmServerManager llmServers,
        ILogger<LlmServerBroadcaster> logger)
    {
        _hubContext = hubContext;
        _llmServers = llmServers;
        _logger = logger;
    }

    public async Task BroadcastConfigurationChangeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var servers = await _llmServers.GetAllLlmServersAsync(cancellationToken);
            var dtos = servers.Select(LlmServerMapping.MapToDto).ToList();

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.LlmServersConfigChanged, new
            {
                timestamp = DateTime.UtcNow,
                serverCount = dtos.Count,
                enabledCount = dtos.Count(s => s.IsEnabled),
                servers = dtos
            }, cancellationToken);

            _logger.LogDebug("Broadcasted LlmServersConfigChanged event");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast LlmServersConfigChanged event");
        }
    }

    public async Task BroadcastMetricsUpdateAsync(LlmServer server, CancellationToken cancellationToken = default)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.LlmServerMetricsUpdate, new
            {
                timestamp = DateTime.UtcNow,
                serverId = server.Id,
                serverName = server.Name,
                metrics = new
                {
                    HealthStatus = server.HealthStatus.ToString(),
                    LastHealthCheck = server.LastHealthCheck,
                    LastResponseTimeMs = server.LastResponseTimeMs,
                    LastCpuPercent = server.LastCpuPercent,
                    LastMemoryPercent = server.LastMemoryPercent,
                    LastGpuMemoryPercent = server.LastGpuMemoryPercent,
                    ConsecutiveFailures = server.ConsecutiveFailures,
                    TotalRequestsProcessed = server.TotalRequestsProcessed,
                    TotalSuccessfulRequests = server.TotalSuccessfulRequests,
                    TotalFailedRequests = server.TotalFailedRequests,
                    AverageResponseTimeMs = server.AverageResponseTimeMs,
                    LoadedModels = server.LoadedModels,
                    LoadScore = server.CalculateLoadScore(),
                    SuccessRate = server.SuccessRate,
                    UpdatedAt = server.UpdatedAt
                }
            }, cancellationToken);

            _logger.LogDebug("Broadcasted LlmServerMetricsUpdate event for server {Id}", server.Id);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to broadcast LlmServerMetricsUpdate event for server {Id}", server.Id);
        }
    }
}
