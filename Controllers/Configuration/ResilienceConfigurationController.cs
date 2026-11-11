using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration;

using SailNexus.Infrastructure;
using ResilienceConfiguration = SailNexus.Models.Configuration.ResilienceConfiguration;

namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ResilienceConfigurationController : ApiControllerBase
{
    private readonly IReliabilityConfigurationManager _configManager;
    private readonly ILogger<ResilienceConfigurationController> _logger;

    public ResilienceConfigurationController(
        IReliabilityConfigurationManager configManager,
        ILogger<ResilienceConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ResilienceConfigurationDto>>> GetResilienceConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetResilienceConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ResilienceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting resilience configuration");
            return StatusCode(500, ApiResponse<ResilienceConfigurationDto>.InternalError("Failed to get resilience configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ResilienceConfigurationDto>>> UpdateResilienceConfiguration([FromBody] UpdateResilienceConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateResilienceConfigurationAsync(request, cancellationToken);

            _logger.LogInformation("Resilience configuration updated: MaxRetries={MaxRetries}, CircuitBreakerEnabled={CBEnabled}, Timeout={Timeout}s",
                config.MaxRetries, config.EnableCircuitBreaker, config.TimeoutSeconds);

            return Ok(ApiResponse<ResilienceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating resilience configuration");
            return StatusCode(500, ApiResponse<ResilienceConfigurationDto>.InternalError("Failed to update resilience configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ResilienceConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetResilienceToDefaultsAsync(cancellationToken);

            _logger.LogInformation("Resilience configuration reset to defaults");

            return Ok(ApiResponse<ResilienceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting resilience configuration");
            return StatusCode(500, ApiResponse<ResilienceConfigurationDto>.InternalError("Failed to reset resilience configuration"));
        }
    }

    private static ResilienceConfigurationDto MapToDto(ResilienceConfiguration config)
    {
        return new ResilienceConfigurationDto
        {
            Id = config.Id,
            MaxRetries = config.MaxRetries,
            BaseDelaySeconds = config.BaseDelaySeconds,
            MaxDelaySeconds = config.MaxDelaySeconds,
            TimeoutSeconds = config.TimeoutSeconds,
            CircuitBreakerFailureThreshold = config.CircuitBreakerFailureThreshold,
            CircuitBreakerDurationSeconds = config.CircuitBreakerDurationSeconds,
            EnableCircuitBreaker = config.EnableCircuitBreaker,
            BulkheadMaxParallelization = config.BulkheadMaxParallelization,
            BulkheadMaxQueuingActions = config.BulkheadMaxQueuingActions,
            PythonScraperMaxRetries = config.PythonScraperMaxRetries,
            PythonScraperBaseDelay = config.PythonScraperBaseDelay,
            PythonScraperMaxDelay = config.PythonScraperMaxDelay,
            PythonScraperTimeout = config.PythonScraperTimeout,
            PythonScraperCBDuration = config.PythonScraperCBDuration,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
