using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Services.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Per-server runtime operations: single-server connectivity test,
/// metrics ingestion + batch health updates from the Python worker
/// (API-key authenticated), and maintenance-mode toggling. Shares
/// the <c>/api/llmserver</c> prefix with the sibling Servers /
/// Discovery / Models controllers — the T-0687 partial-class split
/// keeps every URL byte-for-byte stable.
/// </summary>
[ApiController]
[Route("api/llmserver")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmServerOperationsController : ApiControllerBase
{
    private readonly ILlmServerManager _llmServers;
    private readonly ILlmServerHealthProbe _healthProbe;
    private readonly ILlmServerBroadcaster _broadcaster;
    private readonly ILogger<LlmServerOperationsController> _logger;

    public LlmServerOperationsController(
        ILlmServerManager llmServers,
        ILlmServerHealthProbe healthProbe,
        ILlmServerBroadcaster broadcaster,
        ILogger<LlmServerOperationsController> logger)
    {
        _llmServers = llmServers;
        _healthProbe = healthProbe;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    [HttpPost("{id:int}/test")]
    [ProducesResponseType(typeof(ServerTestResult), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ServerTestResult>>> TestServerConnection(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.GetLlmServerAsync(id, cancellationToken);

            if (server == null)
            {
                _logger.LogWarning("LLM server not found for test: {Id}", id);
                return NotFound(ApiResponse<ServerTestResult>.NotFound($"LLM server with ID {id} not found"));
            }

            var result = await _healthProbe.TestLlmConnectionAsync(server.Url, server.ApiKey, cancellationToken);

            // Update server health status via manager
            await _llmServers.UpdateLlmServerHealthAsync(
                id,
                result.IsHealthy,
                result.ResponseTimeMs,
                result.LoadedModels,
                cancellationToken);

            _logger.LogInformation("Connection test for LLM server {Id} ({Name}): {Status}",
                id, server.Name, result.IsHealthy ? "Success" : "Failed");

            // Reload server to get updated state and broadcast
            var updatedServer = await _llmServers.GetLlmServerAsync(id, cancellationToken);
            if (updatedServer != null)
            {
                await _broadcaster.BroadcastMetricsUpdateAsync(updatedServer, cancellationToken);
            }

            return Ok(ApiResponse<ServerTestResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing LLM server connection {Id}", id);
            return StatusCode(500, ApiResponse<ServerTestResult>.InternalError("Failed to test server connection"));
        }
    }

    /// <summary>
    /// Update server metrics from Python service (API key authentication)
    /// </summary>
    [HttpPost("{id:int}/metrics")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(LlmServerDto), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<LlmServerDto>> UpdateServerMetrics(
        int id,
        [FromBody] UpdateLlmServerMetricsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.UpdateLlmServerMetricsAsync(id, request, cancellationToken);
            _logger.LogDebug("Updated metrics for LLM server {Id} ({Name})", id, server.Name);

            // Broadcast metrics update via SignalR
            await _broadcaster.BroadcastMetricsUpdateAsync(server, cancellationToken);

            return Ok(LlmServerMapping.MapToDto(server));
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("LLM server not found for metrics update: {Id}", id);
            return NotFound(new { error = $"LLM server with ID {id} not found" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating LLM server metrics {Id}", id);
            return StatusCode(500, new { error = "Failed to update server metrics" });
        }
    }

    /// <summary>
    /// Get enabled LLM servers for Python service (API key authentication)
    /// </summary>
    [HttpGet("for-python")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(List<LlmServerForPythonDto>), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<List<LlmServerForPythonDto>>> GetServersForPython(CancellationToken cancellationToken = default)
    {
        try
        {
            var servers = await _llmServers.GetEnabledLlmServersForPythonAsync(cancellationToken);

            var dtos = servers.Select(s => new LlmServerForPythonDto
            {
                Id = s.Id,
                Name = s.Name,
                Url = s.Url,
                ApiKey = s.ApiKey,
                Priority = s.Priority,
                Weight = s.Weight,
                // Floor to 1 so a corrupt/zero row can never tell the Python
                // worker to size a semaphore < 1. The scraper trusts this value
                // as the per-server concurrency cap (single source of truth).
                MaxConcurrentRequests = Math.Max(1, s.MaxConcurrentRequests),
                // Resource group: servers sharing a group hold a shared
                // cross-server slot (combined cap), so the scraper can serialize
                // e.g. two CPU-bound servers that can't both run at once.
                ResourceGroup = string.IsNullOrWhiteSpace(s.ResourceGroup) ? null : s.ResourceGroup,
                ResourceGroupMaxConcurrent = string.IsNullOrWhiteSpace(s.ResourceGroup)
                    ? null
                    : Math.Max(1, s.ResourceGroupMaxConcurrent ?? 1),
                HealthStatus = s.HealthStatus.ToString(),
                LastResponseTimeMs = s.LastResponseTimeMs,
                LoadScore = s.CalculateLoadScore(),
                LoadedModels = s.LoadedModels,
                Tags = s.Tags,
                ServerType = s.ServerType.ToString(),
                UseModelWhitelist = s.UseModelWhitelist,
                UseModelBlacklist = s.UseModelBlacklist,
                TimeoutSecondsOverride = s.TimeoutSecondsOverride,
                DetectedContextWindow = s.DetectedContextWindow,
                ModelConfigs = s.ModelConfigs?.Select(m => new ModelConfigForPythonDto
                {
                    ModelName = m.ModelName,
                    ModelType = (int)m.ModelType,
                    ListMode = (int)m.ListMode,
                    IsEnabled = m.IsEnabled,
                    Priority = m.Priority,
                    ContextWindowOverride = m.ContextWindowOverride,
                    NumPredictOverride = m.NumPredictOverride,
                    MaxTokensOverride = m.MaxTokensOverride,
                    TemperatureOverride = m.TemperatureOverride,
                    TopKOverride = m.TopKOverride,
                    TopPOverride = m.TopPOverride,
                }).ToList() ?? new List<ModelConfigForPythonDto>()
            }).ToList();

            _logger.LogDebug("Retrieved {Count} enabled LLM servers for Python service", dtos.Count);
            return Ok(dtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM servers for Python service");
            return StatusCode(500, new { error = "Failed to retrieve LLM servers" });
        }
    }

    [HttpPost("health")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> BatchUpdateServerHealth(
        [FromBody] List<BatchHealthUpdateItem> healthUpdates,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (healthUpdates == null || healthUpdates.Count == 0)
            {
                _logger.LogWarning("BatchUpdateServerHealth received empty or null payload");
                return Ok(ApiResponse<BatchHealthUpdateResponse>.Ok(new BatchHealthUpdateResponse(0, 0, "No updates provided")));
            }

            _logger.LogDebug("BatchUpdateServerHealth received {Count} health updates", healthUpdates.Count);

            var updatedCount = await _llmServers.BatchUpdateServerHealthAsync(healthUpdates, cancellationToken);

            _logger.LogDebug("Batch health update complete: Updated {UpdatedCount}/{TotalCount} server(s)",
                updatedCount, healthUpdates.Count);

            // Broadcast metrics update via SignalR for each updated server
            var serverIds = healthUpdates.Where(h => h.ServerId.HasValue).Select(h => h.ServerId!.Value).Distinct();
            foreach (var serverId in serverIds)
            {
                var server = await _llmServers.GetLlmServerAsync(serverId, cancellationToken);
                if (server != null)
                {
                    await _broadcaster.BroadcastMetricsUpdateAsync(server, cancellationToken);
                }
            }

            return Ok(ApiResponse<BatchHealthUpdateResponse>.Ok(new BatchHealthUpdateResponse(updatedCount, healthUpdates.Count, null)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error batch updating LLM server health: {ErrorType} - {Error}", ex.GetType().Name, ex.Message);
            return StatusCode(500, new { error = $"Failed to update server health: {ex.Message}" });
        }
    }

    [HttpPost("{id:int}/maintenance")]
    [ProducesResponseType(typeof(LlmServerDto), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerDto>>> ToggleMaintenanceMode(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.ToggleServerMaintenanceModeAsync(id, cancellationToken);
            _logger.LogInformation("Toggled maintenance mode for LLM server {Id} ({Name}): {Status}",
                id, server.Name, server.HealthStatus);

            // When exiting maintenance, immediately run a health check so the
            // server doesn't sit in Unknown status until the next periodic check.
            if (server.HealthStatus != Models.Configuration.LlmServerHealthStatus.Maintenance)
            {
                try
                {
                    var result = await _healthProbe.TestLlmConnectionAsync(server.Url, server.ApiKey, cancellationToken);
                    await _llmServers.UpdateLlmServerHealthAsync(
                        id, result.IsHealthy, result.ResponseTimeMs, result.LoadedModels, cancellationToken);
                    server = await _llmServers.GetLlmServerAsync(id, cancellationToken)
                             ?? server;
                    _logger.LogInformation(
                        "Post-maintenance health check for server {Id} ({Name}): {Status}",
                        id, server.Name, server.HealthStatus);
                }
                catch (Exception healthEx)
                {
                    _logger.LogWarning(healthEx,
                        "Post-maintenance health check failed for server {Id}, status remains {Status}",
                        id, server.HealthStatus);
                }
            }

            // Broadcast configuration change via SignalR
            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);
            await _broadcaster.BroadcastMetricsUpdateAsync(server, cancellationToken);

            return Ok(ApiResponse<LlmServerDto>.Ok(LlmServerMapping.MapToDto(server)));
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("LLM server not found for maintenance toggle: {Id}", id);
            return NotFound(ApiResponse<LlmServerDto>.NotFound($"LLM server with ID {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling maintenance mode for LLM server {Id}", id);
            return StatusCode(500, ApiResponse<LlmServerDto>.InternalError("Failed to toggle maintenance mode"));
        }
    }
}

public record BatchHealthUpdateResponse(int Updated, int Total, string? Message);
