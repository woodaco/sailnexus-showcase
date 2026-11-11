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
/// Core LLM-server registration surface: list / get / create / update /
/// delete entries in the operator-managed pool. Discovery, runtime
/// operations, and per-server model configs live in their sibling
/// controllers under <c>Controllers/Configuration/</c>:
/// <see cref="LlmServerDiscoveryController"/>,
/// <see cref="LlmServerOperationsController"/>,
/// <see cref="LlmServerModelsController"/>. All four share the
/// <c>/api/llmserver</c> URL prefix so the existing frontend contract is
/// unchanged after the T-0687 partial-class split.
/// </summary>
[ApiController]
[Route("api/llmserver")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmServerController : ApiControllerBase
{
    private readonly ILlmServerManager _llmServers;
    private readonly ILlmServerBroadcaster _broadcaster;
    private readonly ILogger<LlmServerController> _logger;

    public LlmServerController(
        ILlmServerManager llmServers,
        ILlmServerBroadcaster broadcaster,
        ILogger<LlmServerController> logger)
    {
        _llmServers = llmServers;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LlmServerDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<LlmServerDto>>>> GetAllServers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var servers = await _llmServers.GetAllLlmServersAsync(cancellationToken);
            var dtos = servers.Select(LlmServerMapping.MapToDto).ToList();

            _logger.LogInformation("Retrieved {Count} LLM servers", dtos.Count);
            return Ok(ApiResponse<PagedResult<LlmServerDto>>.Ok(dtos.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM servers");
            return StatusCode(500, ApiResponse<PagedResult<LlmServerDto>>.InternalError("Failed to retrieve LLM servers"));
        }
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerDto>>> GetServer(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var server = await _llmServers.GetLlmServerAsync(id, cancellationToken);

            if (server == null)
            {
                _logger.LogWarning("LLM server not found: {Id}", id);
                return NotFound(ApiResponse<LlmServerDto>.NotFound($"LLM server with ID {id} not found"));
            }

            return Ok(ApiResponse<LlmServerDto>.Ok(LlmServerMapping.MapToDto(server)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM server {Id}", id);
            return StatusCode(500, ApiResponse<LlmServerDto>.InternalError("Failed to retrieve LLM server"));
        }
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<LlmServerDto>), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerDto>>> CreateServer([FromBody] CreateLlmServerRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate URL format
            if (string.IsNullOrWhiteSpace(request.Url))
            {
                return BadRequest(ApiResponse<LlmServerDto>.ValidationError("URL is required"));
            }

            if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                return BadRequest(ApiResponse<LlmServerDto>.ValidationError("Invalid URL format. Must be a valid HTTP or HTTPS URL."));
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(ApiResponse<LlmServerDto>.ValidationError("Name is required"));
            }

            // Check for duplicate URL
            if (await _llmServers.LlmServerUrlExistsAsync(request.Url, cancellationToken: cancellationToken))
            {
                return BadRequest(ApiResponse<LlmServerDto>.ValidationError($"A server with URL '{request.Url}' already exists"));
            }

            var server = await _llmServers.CreateLlmServerAsync(request, cancellationToken);
            _logger.LogInformation("Created LLM server: {Name} ({Url})", server.Name, server.Url);

            // Broadcast configuration change via SignalR
            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return CreatedAtAction(nameof(GetServer), new { id = server.Id }, ApiResponse<LlmServerDto>.Ok(LlmServerMapping.MapToDto(server)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating LLM server: {ErrorType} - {Error}", ex.GetType().Name, ex.Message);
            return StatusCode(500, ApiResponse<LlmServerDto>.InternalError($"Failed to create server: {ex.Message}"));
        }
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmServerDto>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmServerDto>>> UpdateServer(int id, [FromBody] UpdateLlmServerRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            // Validate URL if provided
            if (request.Url != null)
            {
                if (string.IsNullOrWhiteSpace(request.Url))
                {
                    return BadRequest(ApiResponse<LlmServerDto>.ValidationError("URL cannot be empty"));
                }

                if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != "http" && uri.Scheme != "https"))
                {
                    return BadRequest(ApiResponse<LlmServerDto>.ValidationError("Invalid URL format. Must be a valid HTTP or HTTPS URL."));
                }

                // Check for duplicate URL (excluding current server)
                if (await _llmServers.LlmServerUrlExistsAsync(request.Url, id, cancellationToken))
                {
                    return BadRequest(ApiResponse<LlmServerDto>.ValidationError($"A server with URL '{request.Url}' already exists"));
                }
            }

            var server = await _llmServers.UpdateLlmServerAsync(id, request, cancellationToken);
            _logger.LogInformation("Updated LLM server: {Id} ({Name})", server.Id, server.Name);

            // Broadcast configuration change via SignalR
            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return Ok(ApiResponse<LlmServerDto>.Ok(LlmServerMapping.MapToDto(server)));
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("LLM server not found for update: {Id}", id);
            return NotFound(ApiResponse<LlmServerDto>.NotFound($"LLM server with ID {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating LLM server {Id}", id);
            return StatusCode(500, ApiResponse<LlmServerDto>.InternalError("Failed to update LLM server"));
        }
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> DeleteServer(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _llmServers.DeleteLlmServerAsync(id, cancellationToken);
            _logger.LogInformation("Deleted LLM server: {Id}", id);

            // Broadcast configuration change via SignalR
            await _broadcaster.BroadcastConfigurationChangeAsync(cancellationToken);

            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            _logger.LogWarning("LLM server not found for deletion: {Id}", id);
            return NotFound(ApiResponse<object>.NotFound($"LLM server with ID {id} not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting LLM server {Id}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to delete LLM server"));
        }
    }
}
