using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Python-bootstrap surface for the LLM-provider catalog. Returns the
/// list of enabled providers with decrypted API keys so the Python
/// scraper can construct outbound LLM clients without a round-trip to
/// the encrypted configuration store. ApiKey-scheme authenticated; the
/// class-level <c>[Authorize(Roles = AdminOrSuperAdmin)]</c> is preserved
/// so admin users can also hit the endpoint from the browser if needed,
/// matching the original partial-class behavior. Shares the
/// <c>/api/llmprovider</c> prefix with <see cref="LlmProviderController"/>
/// (registration CRUD) and <see cref="LlmProviderOperationsController"/>
/// (per-provider operations) so every URL is preserved byte-for-byte
/// across the T-0687 partial-class split.
/// </summary>
[ApiController]
[Route("api/llmprovider")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmProviderPythonController : ApiControllerBase
{
    private readonly ILlmProviderManager _llmProviders;
    private readonly IConfiguration _configuration;
    private readonly ILogger<LlmProviderPythonController> _logger;

    public LlmProviderPythonController(
        ILlmProviderManager llmProviders,
        IConfiguration configuration,
        ILogger<LlmProviderPythonController> logger)
    {
        _llmProviders = llmProviders;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Get providers for Python service (includes decrypted API keys - internal only)
    /// </summary>
    [HttpGet("for-python")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(List<LlmProviderForPythonDto>), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<List<LlmProviderForPythonDto>>> GetProvidersForPython(CancellationToken cancellationToken = default)
    {
        try
        {
            var providers = await _llmProviders.GetEnabledLlmProvidersForPythonAsync(cancellationToken);
            var dtos = providers.Select(p => LlmProviderMapping.MapToForPythonDto(p, _configuration)).ToList();

            return Ok(dtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting LLM providers for Python service");
            return StatusCode(500, new { error = "Failed to get LLM providers" });
        }
    }
}
