using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using System.Text.Json;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Network-discovery + bulk-health surface for the LLM-server pool —
/// scans for new servers, refreshes health for the whole pool, auto-
/// configures the operator-preferred model selection, and detects
/// per-model embedding dimensions. Shares the <c>/api/llmserver</c>
/// prefix with <see cref="LlmServerController"/> et al. so existing
/// frontend URLs are preserved byte-for-byte across the T-0687 split.
/// </summary>
[ApiController]
[Route("api/llmserver")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmServerDiscoveryController : ApiControllerBase
{
    private readonly ILlmServerManager _llmServers;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILlmModelAutoConfigurator _autoConfigurator;
    private readonly ILlmModelDiscoveryService _modelDiscovery;
    private readonly ILlmEmbeddingDimensionDetector _dimensionDetector;
    private readonly ILlmServerHealthProbe _healthProbe;
    private readonly ILlmServerBroadcaster _broadcaster;
    private readonly ILogger<LlmServerDiscoveryController> _logger;

    public LlmServerDiscoveryController(
        ILlmServerManager llmServers,
        IPythonScraperHttpClient pythonClient,
        ILlmModelAutoConfigurator autoConfigurator,
        ILlmModelDiscoveryService modelDiscovery,
        ILlmEmbeddingDimensionDetector dimensionDetector,
        ILlmServerHealthProbe healthProbe,
        ILlmServerBroadcaster broadcaster,
        ILogger<LlmServerDiscoveryController> logger)
    {
        _llmServers = llmServers;
        _pythonClient = pythonClient;
        _autoConfigurator = autoConfigurator;
        _modelDiscovery = modelDiscovery;
        _dimensionDetector = dimensionDetector;
        _healthProbe = healthProbe;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    [HttpPost("refresh-health")]
    [ProducesResponseType(typeof(ApiResponse<List<LlmServerDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<LlmServerDto>>>> RefreshAllServerHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var servers = await _llmServers.GetAllLlmServersAsync(cancellationToken);
            var enabledServers = servers.Where(s => s.IsEnabled && s.HealthStatus != Models.Configuration.LlmServerHealthStatus.Maintenance).ToList();

            // Run HTTP health checks in parallel (no DB access)
            var healthCheckTasks = enabledServers.Select(async server =>
            {
                try
                {
                    var result = await _healthProbe.TestLlmConnectionAsync(server.Url, server.ApiKey, cancellationToken);
                    return (server.Id, server.Name, result.IsHealthy, result.ResponseTimeMs, result.LoadedModels, Error: (Exception?)null);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health check failed for server {Id} ({Name})", server.Id, server.Name);
                    return (server.Id, server.Name, IsHealthy: false, ResponseTimeMs: 0.0, LoadedModels: (List<string>?)null, Error: (Exception?)ex);
                }
            });

            var results = await Task.WhenAll(healthCheckTasks);

            // Update DB sequentially to avoid concurrent DbContext access
            foreach (var r in results)
            {
                await _llmServers.UpdateLlmServerHealthAsync(r.Id, r.IsHealthy, r.ResponseTimeMs, r.LoadedModels, cancellationToken);
            }

            // Reload all servers with updated state
            var updatedServers = await _llmServers.GetAllLlmServersAsync(cancellationToken);
            var dtos = updatedServers.Select(LlmServerMapping.MapToDto).ToList();

            // Broadcast updated state
            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            _logger.LogInformation("Refreshed health for {Count} servers", enabledServers.Count);

            return Ok(ApiResponse<List<LlmServerDto>>.Ok(dtos));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing server health");
            return StatusCode(500, ApiResponse<List<LlmServerDto>>.InternalError("Failed to refresh server health"));
        }
    }

    [HttpPost("discover")]
    [ProducesResponseType(typeof(ApiResponse<DiscoverServersResponse>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<DiscoverServersResponse>>> DiscoverServers([FromBody] DiscoverServersRequest? request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting LLM server discovery...");

            // Forward request to Python service
            using var client = _pythonClient.CreateClient(TimeSpan.FromMinutes(2)); // Network scanning can take time

            var pythonRequest = new
            {
                networks = request?.Networks,
                include_localhost = request?.IncludeLocalhost ?? true
            };

            var jsonContent = new StringContent(
                JsonSerializer.Serialize(pythonRequest),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            var response = await client.PostAsync(_pythonClient.BuildUrl("/api/v1/llm/discover-servers"), jsonContent, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Python discovery endpoint failed: {StatusCode} - {Content}", response.StatusCode, errorContent);
                return StatusCode(500, ApiResponse<DiscoverServersResponse>.InternalError($"Discovery failed: {response.StatusCode}"));
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var discoveryResult = JsonSerializer.Deserialize<DiscoverServersResponse>(responseContent, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (discoveryResult == null)
            {
                return StatusCode(500, ApiResponse<DiscoverServersResponse>.InternalError("Failed to parse discovery response"));
            }

            _logger.LogInformation("Discovery completed: found {Count} servers", discoveryResult.Servers?.Count ?? 0);

            return Ok(ApiResponse<DiscoverServersResponse>.Ok(discoveryResult));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during LLM server discovery");
            return StatusCode(500, ApiResponse<DiscoverServersResponse>.InternalError("Discovery failed."));
        }
    }

    [HttpPost("add-discovered")]
    [ProducesResponseType(typeof(ApiResponse<List<LlmServerDto>>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<LlmServerDto>>>> AddDiscoveredServers([FromBody] List<AddDiscoveredServerRequest> servers, CancellationToken cancellationToken = default)
    {
        try
        {
            if (servers == null || servers.Count == 0)
            {
                return BadRequest(ApiResponse<List<LlmServerDto>>.ValidationError("No servers provided"));
            }

            var addedServers = await _llmServers.AddDiscoveredServersAsync(servers, cancellationToken);

            if (addedServers.Count > 0)
            {
                await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);
                _logger.LogInformation("Added {Count} discovered servers", addedServers.Count);
            }

            return Ok(ApiResponse<List<LlmServerDto>>.Ok(addedServers.Select(LlmServerMapping.MapToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding discovered servers");
            return StatusCode(500, ApiResponse<List<LlmServerDto>>.InternalError("Failed to add discovered servers"));
        }
    }

    [HttpPost("auto-configure")]
    [ProducesResponseType(typeof(ApiResponse<AutoConfigResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<AutoConfigResult>>> AutoConfigure(
        [FromQuery] bool forceUpdate = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Auto-configure requested (forceUpdate={ForceUpdate})", forceUpdate);
            var result = await _autoConfigurator.AutoConfigureAsync(forceUpdate, cancellationToken);

            if (result.Success)
            {
                _logger.LogInformation(
                    "Auto-configure completed: Text={TextModel}, Vision={VisionModel}, Embedding={EmbeddingModel}",
                    result.SelectedTextModel ?? "none",
                    result.SelectedVisionModel ?? "none",
                    result.SelectedEmbeddingModel ?? "none");
            }
            else
            {
                _logger.LogWarning("Auto-configure failed: {Message}", result.Message);
            }

            return Ok(ApiResponse<AutoConfigResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during auto-configuration");
            return StatusCode(500, ApiResponse<AutoConfigResult>.InternalError("Auto-configuration failed."));
        }
    }

    [HttpGet("discover-models")]
    [ProducesResponseType(typeof(ApiResponse<List<DiscoveredModel>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<List<DiscoveredModel>>>> DiscoverModels(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Model discovery requested");
            var models = await _modelDiscovery.DiscoverModelsAsync(cancellationToken);

            _logger.LogInformation("Discovered {Count} models across all servers", models.Count);
            return Ok(ApiResponse<List<DiscoveredModel>>.Ok(models));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during model discovery");
            return StatusCode(500, ApiResponse<List<DiscoveredModel>>.InternalError("Model discovery failed."));
        }
    }

    [HttpGet("{serverId:int}/detect-embedding-dimension")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<object>>> DetectEmbeddingDimension(
        int serverId,
        [FromQuery] string modelName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.GetLlmServerAsync(serverId, cancellationToken);
            if (server == null)
            {
                return NotFound(ApiResponse<object>.NotFound($"Server with ID {serverId} not found"));
            }

            if (string.IsNullOrWhiteSpace(modelName))
            {
                return BadRequest(ApiResponse<object>.ValidationError("modelName query parameter is required"));
            }

            _logger.LogInformation("Detecting embedding dimension for {Model} on {Server}", modelName, server.Name);
            var dimension = await _dimensionDetector.DetectEmbeddingDimensionAsync(server.Url, modelName, cancellationToken);

            return Ok(ApiResponse<object>.Ok(new
            {
                serverName = server.Name,
                serverUrl = server.Url,
                modelName = modelName,
                dimension = dimension,
                detected = dimension.HasValue
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting embedding dimension");
            return StatusCode(500, ApiResponse<object>.InternalError("Detection failed."));
        }
    }
}
