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
/// Per-server model-binding surface: CRUD on the model configs attached
/// to a registered LLM server, tuning overrides, sync against the
/// remote server's loaded models, and whitelist/blacklist toggling.
/// Distinct from the global model catalog (<c>/api/llm/model-catalog</c>)
/// and from model files on disk (<c>/api/llm/model-files</c>) — this
/// controller owns only the <c>LlmServerModelConfig</c> rows that
/// describe how a specific server should treat a specific model name.
/// Shares the <c>/api/llmserver</c> prefix with the sibling Servers /
/// Discovery / Operations controllers (T-0687 partial-class split).
/// </summary>
[ApiController]
[Route("api/llmserver")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmServerModelsController : ApiControllerBase
{
    private readonly ILlmServerManager _llmServers;
    private readonly ILlmServerModelManager _llmServerModels;
    private readonly ILlmServerHealthProbe _healthProbe;
    private readonly ILlmServerBroadcaster _broadcaster;
    private readonly ILogger<LlmServerModelsController> _logger;

    public LlmServerModelsController(
        ILlmServerManager llmServers,
        ILlmServerModelManager llmServerModels,
        ILlmServerHealthProbe healthProbe,
        ILlmServerBroadcaster broadcaster,
        ILogger<LlmServerModelsController> logger)
    {
        _llmServers = llmServers;
        _llmServerModels = llmServerModels;
        _healthProbe = healthProbe;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    [HttpGet("{serverId:int}/models")]
    [ProducesResponseType(typeof(ApiResponse<List<LlmServerModelConfigDto>>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<LlmServerModelConfigDto>>>> GetServerModels(int serverId, CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.GetLlmServerAsync(serverId, cancellationToken);
            if (server == null)
            {
                return NotFound(ApiResponse<List<LlmServerModelConfigDto>>.NotFound($"LLM server with ID {serverId} not found"));
            }

            var configs = await _llmServerModels.GetServerModelConfigsAsync(serverId, cancellationToken);
            return Ok(ApiResponse<List<LlmServerModelConfigDto>>.Ok(configs.Select(LlmServerMapping.MapModelConfigToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving model configs for server {ServerId}", serverId);
            return StatusCode(500, ApiResponse<List<LlmServerModelConfigDto>>.InternalError("Failed to retrieve model configurations"));
        }
    }

    [HttpPost("{serverId:int}/models")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerModelConfigDto>), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerModelConfigDto>>> AddServerModel(
        int serverId,
        [FromBody] CreateModelConfigRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmServerModels.AddServerModelConfigAsync(serverId, request, cancellationToken);
            _logger.LogInformation("Added model config '{Model}' to server {ServerId}", request.ModelName, serverId);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return CreatedAtAction(nameof(GetServerModels), new { serverId }, ApiResponse<LlmServerModelConfigDto>.Ok(LlmServerMapping.MapModelConfigToDto(config)));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<LlmServerModelConfigDto>.NotFound(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<LlmServerModelConfigDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding model config to server {ServerId}", serverId);
            return StatusCode(500, ApiResponse<LlmServerModelConfigDto>.InternalError("Failed to add model configuration"));
        }
    }

    [HttpPut("{serverId:int}/models/{configId:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerModelConfigDto>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerModelConfigDto>>> UpdateServerModel(
        int serverId,
        int configId,
        [FromBody] UpdateModelConfigRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmServerModels.UpdateServerModelConfigAsync(serverId, configId, request, cancellationToken);
            _logger.LogInformation("Updated model config {ConfigId} for server {ServerId}", configId, serverId);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<LlmServerModelConfigDto>.Ok(LlmServerMapping.MapModelConfigToDto(config)));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<LlmServerModelConfigDto>.NotFound(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<LlmServerModelConfigDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating model config {ConfigId} for server {ServerId}", configId, serverId);
            return StatusCode(500, ApiResponse<LlmServerModelConfigDto>.InternalError("Failed to update model configuration"));
        }
    }

    /// <summary>
    /// Update per-model tuning overrides (context window, sampling, output length).
    /// Separate from <see cref="UpdateServerModel"/> so the admin UI's Tune drawer
    /// doesn't accidentally mutate model type flags, list-mode, or priority.
    /// </summary>
    [HttpPut("{serverId:int}/models/{configId:int}/tuning")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerModelConfigDto>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerModelConfigDto>>> UpdateServerModelTuning(
        int serverId,
        int configId,
        [FromBody] UpdateLlmServerModelConfigTuningRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmServerModels.UpdateModelConfigTuningAsync(serverId, configId, request, cancellationToken);
            _logger.LogInformation(
                "Updated tuning for model {ModelName} (config {ConfigId}, server {ServerId})",
                config.ModelName, configId, serverId);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<LlmServerModelConfigDto>.Ok(LlmServerMapping.MapModelConfigToDto(config)));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<LlmServerModelConfigDto>.NotFound(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<LlmServerModelConfigDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating model tuning (config {ConfigId}, server {ServerId})", configId, serverId);
            return StatusCode(500, ApiResponse<LlmServerModelConfigDto>.InternalError("Failed to update model tuning"));
        }
    }

    [HttpDelete("{serverId:int}/models/{configId:int}")]
    [ProducesResponseType(typeof(ApiResponse<DeleteModelConfigResponse>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<DeleteModelConfigResponse>>> DeleteServerModel(int serverId, int configId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _llmServerModels.DeleteServerModelConfigAsync(serverId, configId, cancellationToken);
            _logger.LogInformation("Deleted model config {ConfigId} from server {ServerId}", configId, serverId);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<DeleteModelConfigResponse>.Ok(new DeleteModelConfigResponse("Model configuration deleted")));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DeleteModelConfigResponse>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting model config {ConfigId} from server {ServerId}", configId, serverId);
            return StatusCode(500, ApiResponse<DeleteModelConfigResponse>.InternalError("Failed to delete model configuration"));
        }
    }

    [HttpPost("{serverId:int}/models/sync")]
    [ProducesResponseType(typeof(ApiResponse<ModelSyncResult>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ModelSyncResult>>> SyncServerModels(int serverId, CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.GetLlmServerAsync(serverId, cancellationToken);

            if (server == null)
            {
                return NotFound(ApiResponse<ModelSyncResult>.NotFound($"LLM server with ID {serverId} not found"));
            }

            // Test connection and get available models
            var testResult = await _healthProbe.TestLlmConnectionAsync(server.Url, server.ApiKey, cancellationToken);
            if (!testResult.IsHealthy || testResult.LoadedModels == null)
            {
                return Ok(ApiResponse<ModelSyncResult>.Ok(new ModelSyncResult
                {
                    Success = false,
                    Error = testResult.ErrorMessage ?? "Could not connect to server or retrieve models"
                }));
            }

            var result = await _llmServerModels.SyncServerModelsAsync(serverId, testResult.LoadedModels, cancellationToken);

            _logger.LogInformation("Synced models for server {ServerId}: {Added} added, {Updated} updated",
                serverId, result.ModelsAdded, result.ModelsUpdated);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<ModelSyncResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing models for server {ServerId}", serverId);
            return StatusCode(500, ApiResponse<ModelSyncResult>.InternalError("Failed to sync models"));
        }
    }

    [HttpPut("{serverId:int}/list-mode")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerDto>>> UpdateServerListMode(
        int serverId,
        [FromBody] UpdateServerListModeRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServerModels.UpdateServerListModeAsync(serverId, request, cancellationToken);
            _logger.LogInformation("Updated list mode for server {ServerId}: Whitelist={Whitelist}, Blacklist={Blacklist}",
                serverId, server.UseModelWhitelist, server.UseModelBlacklist);

            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<LlmServerDto>.Ok(LlmServerMapping.MapToDto(server)));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(ApiResponse<LlmServerDto>.NotFound($"LLM server with ID {serverId} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating list mode for server {ServerId}", serverId);
            return StatusCode(500, ApiResponse<LlmServerDto>.InternalError("Failed to update server list mode"));
        }
    }
}

public record DeleteModelConfigResponse(string Message);
