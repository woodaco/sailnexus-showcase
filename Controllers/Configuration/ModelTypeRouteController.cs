using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ModelTypeRouteController : ApiControllerBase
{
    private readonly ILlmModelRouteManager _routes;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ModelTypeRouteController> _logger;

    public ModelTypeRouteController(
        ILlmModelRouteManager routes,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ModelTypeRouteController> logger)
    {
        _routes = routes;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<ModelTypeRouteDto>>), 200)]
    public async Task<ActionResult<ApiResponse<List<ModelTypeRouteDto>>>> GetAllRoutes(CancellationToken cancellationToken = default)
    {
        try
        {
            var routes = await _routes.GetAllModelTypeRoutesAsync(cancellationToken);
            var dtos = routes.Select(MapToDto).ToList();
            return Ok(ApiResponse<List<ModelTypeRouteDto>>.Ok(dtos));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting model type routes");
            return StatusCode(500, ApiResponse<List<ModelTypeRouteDto>>.InternalError("Failed to get model type routes"));
        }
    }

    [HttpGet("{modelType}")]
    [ProducesResponseType(typeof(ApiResponse<List<ModelTypeRouteDto>>), 200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<ApiResponse<List<ModelTypeRouteDto>>>> GetRoutesByType(string modelType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!TryParseModelType(modelType, out var parsedType))
                return BadRequest(ApiResponse<List<ModelTypeRouteDto>>.ValidationError($"Invalid model type: {modelType}. Valid values: TextGeneration, Embedding, Vision"));

            var routes = await _routes.GetModelTypeRoutesAsync(parsedType, cancellationToken);
            var dtos = routes.Select(MapToDto).ToList();
            return Ok(ApiResponse<List<ModelTypeRouteDto>>.Ok(dtos));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting routes for model type {ModelType}", modelType);
            return StatusCode(500, ApiResponse<List<ModelTypeRouteDto>>.InternalError("Failed to get routes"));
        }
    }

    [HttpPut("{modelType}")]
    [ProducesResponseType(typeof(ApiResponse<List<ModelTypeRouteDto>>), 200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<ApiResponse<List<ModelTypeRouteDto>>>> UpdateRoutes(string modelType, [FromBody] UpdateModelTypeRoutesRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!TryParseModelType(modelType, out var parsedType))
                return BadRequest(ApiResponse<List<ModelTypeRouteDto>>.ValidationError($"Invalid model type: {modelType}. Valid values: TextGeneration, Embedding, Vision"));

            if (request.Routes == null)
                return BadRequest(ApiResponse<List<ModelTypeRouteDto>>.ValidationError("Routes list is required"));

            // Validate each entry
            foreach (var entry in request.Routes)
            {
                var isCloud = entry.TargetType?.Equals("CloudProvider", StringComparison.OrdinalIgnoreCase) == true;
                if (isCloud && entry.ProviderId == null)
                    return BadRequest(ApiResponse<List<ModelTypeRouteDto>>.ValidationError("ProviderId is required for CloudProvider route entries"));
                if (!isCloud && entry.ServerId == null)
                    return BadRequest(ApiResponse<List<ModelTypeRouteDto>>.ValidationError("ServerId is required for LocalServer route entries"));
            }

            var updatedRoutes = await _routes.UpdateModelTypeRoutesAsync(parsedType, request.Routes, cancellationToken);
            var dtos = updatedRoutes.Select(MapToDto).ToList();

            _logger.LogInformation("Updated {Count} route(s) for model type {ModelType}",
                dtos.Count, modelType);

            // Notify Python service so it picks up new routes immediately
            _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

            return Ok(ApiResponse<List<ModelTypeRouteDto>>.Ok(dtos));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating routes for model type {ModelType}", modelType);
            return StatusCode(500, ApiResponse<List<ModelTypeRouteDto>>.InternalError("Failed to update routes"));
        }
    }

    /// <summary>
    /// Get all routes for the Python service (API key authenticated)
    /// </summary>
    [HttpGet("for-python")]    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    [ProducesResponseType(typeof(List<ModelTypeRouteForPythonDto>), 200)]
    [ProducesResponseType(401)]
    public async Task<ActionResult<List<ModelTypeRouteForPythonDto>>> GetRoutesForPython(CancellationToken cancellationToken = default)
    {
        try
        {
            var routes = await _routes.GetAllModelTypeRoutesAsync(cancellationToken);
            var dtos = routes
                .Where(r => r.IsEnabled)
                .Select(r => new ModelTypeRouteForPythonDto
                {
                    Id = r.Id,
                    ModelType = r.ModelType.ToString(),
                    TargetType = r.TargetType.ToString(),
                    ServerId = r.ServerId,
                    ServerUrl = r.Server?.Url,
                    ProviderId = r.ProviderId,
                    Priority = r.Priority,
                    IsEnabled = r.IsEnabled,
                    ModelId = r.ModelId
                })
                .ToList();

            return Ok(dtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting routes for Python service");
            return StatusCode(500, new { error = "Failed to get routes" });
        }
    }

    private static ModelTypeRouteDto MapToDto(ModelTypeRoute route) => new()
    {
        Id = route.Id,
        ModelType = route.ModelType.ToString(),
        TargetType = route.TargetType.ToString(),
        ServerId = route.ServerId,
        ServerName = route.Server?.Name,
        ServerUrl = route.Server?.Url,
        ServerHealthStatus = route.Server?.HealthStatus.ToString(),
        ServerIsEnabled = route.Server?.IsEnabled,
        ProviderId = route.ProviderId,
        ProviderName = route.Provider?.Name,
        ProviderType = route.Provider?.ProviderType.ToString(),
        ProviderIsEnabled = route.Provider?.IsEnabled,
        Priority = route.Priority,
        IsEnabled = route.IsEnabled,
        ModelId = route.ModelId
    };

    private static bool TryParseModelType(string value, out LlmModelType result)
    {
        return Enum.TryParse(value, ignoreCase: true, out result)
            && result != LlmModelType.Unknown;
    }
}
