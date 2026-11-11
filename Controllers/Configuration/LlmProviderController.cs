using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Core LLM-provider registration surface: list / get / get-default /
/// create / update / delete entries in the catalog of LLM service
/// providers (OpenAI, Anthropic, Azure OpenAI, Local, OpenAI-compatible).
/// Per-provider operations (test, set-default, available-models, model
/// CRUD) live in <see cref="LlmProviderOperationsController"/>; the
/// Python bootstrap feed lives in <see cref="LlmProviderPythonController"/>.
/// All three share the <c>/api/llmprovider</c> URL prefix so the existing
/// frontend contract is unchanged after the T-0687 partial-class split.
/// </summary>
[ApiController]
[Route("api/llmprovider")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmProviderController : ApiControllerBase
{
    private readonly ILlmProviderManager _llmProviders;
    private readonly IConfiguration _configuration;
    private readonly ILogger<LlmProviderController> _logger;

    public LlmProviderController(
        ILlmProviderManager llmProviders,
        IConfiguration configuration,
        ILogger<LlmProviderController> logger)
    {
        _llmProviders = llmProviders;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<LlmProviderDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<LlmProviderDto>>>> GetAllProviders(CancellationToken cancellationToken = default)
    {
        try
        {
            var providers = await _llmProviders.GetAllLlmProvidersAsync(cancellationToken);
            var dtos = providers.Select(p => LlmProviderMapping.MapToDto(p, _configuration)).ToList();

            _logger.LogInformation("Retrieved {Count} LLM providers", dtos.Count);
            return Ok(ApiResponse<List<LlmProviderDto>>.Ok(dtos));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM providers");
            return StatusCode(500, ApiResponse<List<LlmProviderDto>>.InternalError("Failed to retrieve LLM providers"));
        }
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderDto>>> GetProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _llmProviders.GetLlmProviderAsync(id, cancellationToken);
            if (provider == null)
            {
                return NotFound(ApiResponse<LlmProviderDto>.NotFound($"LLM provider with ID {id} not found"));
            }

            return Ok(ApiResponse<LlmProviderDto>.Ok(LlmProviderMapping.MapToDto(provider, _configuration)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving LLM provider {Id}", id);
            return StatusCode(500, ApiResponse<LlmProviderDto>.InternalError("Failed to retrieve LLM provider"));
        }
    }

    [HttpGet("default")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderDto>>> GetDefaultProvider(CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _llmProviders.GetDefaultLlmProviderAsync(cancellationToken);
            if (provider == null)
            {
                return NotFound(ApiResponse<LlmProviderDto>.NotFound("No enabled LLM provider found"));
            }

            return Ok(ApiResponse<LlmProviderDto>.Ok(LlmProviderMapping.MapToDto(provider, _configuration)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving default LLM provider");
            return StatusCode(500, ApiResponse<LlmProviderDto>.InternalError("Failed to retrieve default LLM provider"));
        }
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderDto>), 201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderDto>>> CreateProvider([FromBody] CreateLlmProviderRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(ApiResponse<LlmProviderDto>.ValidationError("Name is required"));
            }

            // Check for duplicate name
            if (await _llmProviders.LlmProviderNameExistsAsync(request.Name, cancellationToken: cancellationToken))
            {
                return BadRequest(ApiResponse<LlmProviderDto>.ValidationError($"A provider with name '{request.Name}' already exists"));
            }

            // Validate provider type
            if (!LlmProviderMapping.IsValidProviderType(request.ProviderType))
            {
                return BadRequest(ApiResponse<LlmProviderDto>.ValidationError($"Invalid provider type: {request.ProviderType}"));
            }

            var provider = await _llmProviders.CreateLlmProviderAsync(request, cancellationToken);
            _logger.LogInformation("Created LLM provider: {Name} ({Type})", provider.Name, provider.ProviderType);

            return CreatedAtAction(nameof(GetProvider), new { id = provider.Id }, ApiResponse<LlmProviderDto>.Ok(LlmProviderMapping.MapToDto(provider, _configuration)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating LLM provider");
            return StatusCode(500, ApiResponse<LlmProviderDto>.InternalError($"Failed to create provider: {ex.Message}"));
        }
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderDto>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderDto>>> UpdateProvider(int id, [FromBody] UpdateLlmProviderRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            // Check for duplicate name if name is being changed
            if (!string.IsNullOrEmpty(request.Name) &&
                await _llmProviders.LlmProviderNameExistsAsync(request.Name, id, cancellationToken))
            {
                return BadRequest(ApiResponse<LlmProviderDto>.ValidationError($"A provider with name '{request.Name}' already exists"));
            }

            var provider = await _llmProviders.UpdateLlmProviderAsync(id, request, cancellationToken);
            _logger.LogInformation("Updated LLM provider: {Name}", provider.Name);

            return Ok(ApiResponse<LlmProviderDto>.Ok(LlmProviderMapping.MapToDto(provider, _configuration)));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<LlmProviderDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating LLM provider {Id}", id);
            return StatusCode(500, ApiResponse<LlmProviderDto>.InternalError("Failed to update LLM provider"));
        }
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> DeleteProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _llmProviders.DeleteLlmProviderAsync(id, cancellationToken);
            _logger.LogInformation("Deleted LLM provider: {Id}", id);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting LLM provider {Id}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to delete LLM provider"));
        }
    }
}
