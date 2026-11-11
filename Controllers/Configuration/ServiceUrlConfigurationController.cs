using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ServiceUrlConfigurationController : ApiControllerBase
{
    private readonly IServiceUrlConfigurationManager _configManager;
    private readonly ILogger<ServiceUrlConfigurationController> _logger;

    public ServiceUrlConfigurationController(
        IServiceUrlConfigurationManager configManager,
        ILogger<ServiceUrlConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ServiceUrlConfigurationDto>>> GetServiceUrlConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetServiceUrlConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ServiceUrlConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting service URL configuration");
            return StatusCode(500, ApiResponse<ServiceUrlConfigurationDto>.InternalError("Failed to get service URL configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ServiceUrlConfigurationDto>>> UpdateServiceUrlConfiguration([FromBody] UpdateServiceUrlConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateServiceUrlConfigurationAsync(request, cancellationToken);

            _logger.LogInformation("Service URL configuration updated: Qdrant={Qdrant}, FlareSolverr={FlareSolverr}",
                config.QdrantUrl, config.FlareSolverrUrl);

            return Ok(ApiResponse<ServiceUrlConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating service URL configuration");
            return StatusCode(500, ApiResponse<ServiceUrlConfigurationDto>.InternalError("Failed to update service URL configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ServiceUrlConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetServiceUrlToDefaultsAsync(cancellationToken);

            _logger.LogInformation("Service URL configuration reset to defaults");

            return Ok(ApiResponse<ServiceUrlConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting service URL configuration");
            return StatusCode(500, ApiResponse<ServiceUrlConfigurationDto>.InternalError("Failed to reset service URL configuration"));
        }
    }

    private static ServiceUrlConfigurationDto MapToDto(ServiceUrlConfiguration config)
    {
        return new ServiceUrlConfigurationDto
        {
            Id = config.Id,
            // Internal URLs (for Docker/Python)
            QdrantUrl = config.QdrantUrl,
            FlareSolverrUrl = config.FlareSolverrUrl,
            BackendUrl = config.BackendUrl,
            RedisUrl = config.RedisUrl,
            // External URLs (for ASP.NET/host)
            QdrantUrlExternal = config.QdrantUrlExternal,
            FlareSolverrUrlExternal = config.FlareSolverrUrlExternal,
            RedisUrlExternal = config.RedisUrlExternal,
            // Flags and timeouts
            QdrantEnabled = config.QdrantEnabled,
            FlareSolverrEnabled = config.FlareSolverrEnabled,
            RedisEnabled = config.RedisEnabled,
            ConnectionTimeoutSeconds = config.ConnectionTimeoutSeconds,
            ReadTimeoutSeconds = config.ReadTimeoutSeconds,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
