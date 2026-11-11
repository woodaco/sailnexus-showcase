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
public class ProxyProviderConfigurationController : ApiControllerBase
{
    private readonly IProxyProviderConfigurationManager _configManager;
    private readonly ILogger<ProxyProviderConfigurationController> _logger;

    public ProxyProviderConfigurationController(
        IProxyProviderConfigurationManager configManager,
        ILogger<ProxyProviderConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<ProxyProviderConfigurationDto>>>> GetAllProxyProviders(CancellationToken cancellationToken = default)
    {
        try
        {
            var providers = await _configManager.GetAllProxyProvidersAsync(cancellationToken);
            return Ok(ApiResponse<List<ProxyProviderConfigurationDto>>.Ok(providers.Select(MapToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting proxy provider configurations");
            return StatusCode(500, ApiResponse<List<ProxyProviderConfigurationDto>>.InternalError("Failed to get proxy provider configurations"));
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<ProxyProviderConfigurationDto>>> GetProxyProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _configManager.GetProxyProviderByIdAsync(id, cancellationToken);

            if (provider == null)
            {
                return NotFound(ApiResponse<ProxyProviderConfigurationDto>.NotFound($"Proxy provider with ID {id} not found"));
            }

            return Ok(ApiResponse<ProxyProviderConfigurationDto>.Ok(MapToDto(provider)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting proxy provider configuration {Id}", id);
            return StatusCode(500, ApiResponse<ProxyProviderConfigurationDto>.InternalError("Failed to get proxy provider configuration"));
        }
    }

    [HttpGet("enabled")]
    public async Task<ActionResult<ApiResponse<List<ProxyProviderConfigurationDto>>>> GetEnabledProxyProviders(CancellationToken cancellationToken = default)
    {
        try
        {
            var providers = await _configManager.GetEnabledProxyProvidersAsync(cancellationToken);
            return Ok(ApiResponse<List<ProxyProviderConfigurationDto>>.Ok(providers.Select(MapToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting enabled proxy provider configurations");
            return StatusCode(500, ApiResponse<List<ProxyProviderConfigurationDto>>.InternalError("Failed to get enabled proxy provider configurations"));
        }
    }

    [HttpGet("type/{providerType}")]
    public async Task<ActionResult<ApiResponse<List<ProxyProviderConfigurationDto>>>> GetProxyProvidersByType(string providerType, CancellationToken cancellationToken = default)
    {
        try
        {
            var providers = await _configManager.GetProxyProvidersByTypeAsync(providerType, cancellationToken);
            return Ok(ApiResponse<List<ProxyProviderConfigurationDto>>.Ok(providers.Select(MapToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting proxy provider configurations by type {Type}", providerType);
            return StatusCode(500, ApiResponse<List<ProxyProviderConfigurationDto>>.InternalError("Failed to get proxy provider configurations"));
        }
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProxyProviderConfigurationDto>>> CreateProxyProvider([FromBody] CreateProxyProviderConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = new ProxyProviderConfiguration
            {
                ProviderType = request.ProviderType,
                Name = request.Name,
                IsEnabled = request.IsEnabled,
                CredentialsConfigKey = request.CredentialsConfigKey,
                ProxyHost = request.ProxyHost,
                ProxyPort = request.ProxyPort,
                Protocol = request.Protocol,
                Country = request.Country,
                City = request.City,
                State = request.State,
                SessionType = request.SessionType,
                SessionDurationMinutes = request.SessionDurationMinutes,
                UseResidential = request.UseResidential,
                UseDatacenter = request.UseDatacenter,
                UseMobile = request.UseMobile,
                MaxRequestsPerMinute = request.MaxRequestsPerMinute,
                MaxConcurrentConnections = request.MaxConcurrentConnections,
                ConnectionTimeoutSeconds = request.ConnectionTimeoutSeconds
            };

            // Validate configuration
            var validationErrors = provider.Validate();
            if (validationErrors.Count > 0)
            {
                return BadRequest(ApiResponse<ProxyProviderConfigurationDto>.ValidationError("Validation failed", validationErrors));
            }

            var createdProvider = await _configManager.CreateProxyProviderAsync(provider, cancellationToken);
            _logger.LogInformation("Created proxy provider configuration: {Name} ({Type})", createdProvider.Name, createdProvider.ProviderType);

            return CreatedAtAction(nameof(GetProxyProvider), new { id = createdProvider.Id }, ApiResponse<ProxyProviderConfigurationDto>.Ok(MapToDto(createdProvider)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating proxy provider configuration");
            return StatusCode(500, ApiResponse<ProxyProviderConfigurationDto>.InternalError("Failed to create proxy provider configuration"));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<ProxyProviderConfigurationDto>>> UpdateProxyProvider(int id, [FromBody] UpdateProxyProviderConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _configManager.UpdateProxyProviderAsync(id, request, cancellationToken);

            if (provider == null)
            {
                return NotFound(ApiResponse<ProxyProviderConfigurationDto>.NotFound($"Proxy provider with ID {id} not found"));
            }

            // Validate configuration
            var validationErrors = provider.Validate();
            if (validationErrors.Count > 0)
            {
                return BadRequest(ApiResponse<ProxyProviderConfigurationDto>.ValidationError("Validation failed", validationErrors));
            }

            _logger.LogInformation("Updated proxy provider configuration: {Name} ({Type})", provider.Name, provider.ProviderType);

            return Ok(ApiResponse<ProxyProviderConfigurationDto>.Ok(MapToDto(provider)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating proxy provider configuration {Id}", id);
            return StatusCode(500, ApiResponse<ProxyProviderConfigurationDto>.InternalError("Failed to update proxy provider configuration"));
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteProxyProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var deleted = await _configManager.DeleteProxyProviderAsync(id, cancellationToken);

            if (!deleted)
            {
                return NotFound(ApiResponse<object>.NotFound($"Proxy provider with ID {id} not found"));
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting proxy provider configuration {Id}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to delete proxy provider configuration"));
        }
    }

    [HttpPost("{id}/toggle")]
    public async Task<ActionResult<ApiResponse<ProxyProviderConfigurationDto>>> ToggleProxyProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _configManager.ToggleProxyProviderAsync(id, cancellationToken);

            if (provider == null)
            {
                return NotFound(ApiResponse<ProxyProviderConfigurationDto>.NotFound($"Proxy provider with ID {id} not found"));
            }

            _logger.LogInformation("Toggled proxy provider {Name} to {Status}", provider.Name, provider.IsEnabled ? "enabled" : "disabled");

            return Ok(ApiResponse<ProxyProviderConfigurationDto>.Ok(MapToDto(provider)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling proxy provider configuration {Id}", id);
            return StatusCode(500, ApiResponse<ProxyProviderConfigurationDto>.InternalError("Failed to toggle proxy provider configuration"));
        }
    }

    [HttpPost("{id}/metrics")]    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult> UpdateProxyMetrics(int id, [FromBody] UpdateProxyMetricsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var success = await _configManager.UpdateProxyMetricsAsync(
                id,
                request.RequestCount,
                request.SuccessCount,
                request.FailureCount,
                request.AverageResponseTimeMs,
                request.ErrorMessage,
                cancellationToken);

            if (!success)
            {
                return NotFound(new { error = $"Proxy provider with ID {id} not found" });
            }

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating proxy provider metrics {Id}", id);
            return StatusCode(500, new { error = "Failed to update proxy provider metrics" });
        }
    }

    [HttpPost("{id}/reset-metrics")]
    public async Task<ActionResult<ApiResponse<ProxyProviderConfigurationDto>>> ResetProxyMetrics(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _configManager.ResetProxyMetricsAsync(id, cancellationToken);

            if (provider == null)
            {
                return NotFound(ApiResponse<ProxyProviderConfigurationDto>.NotFound($"Proxy provider with ID {id} not found"));
            }

            _logger.LogInformation("Reset metrics for proxy provider: {Name}", provider.Name);

            return Ok(ApiResponse<ProxyProviderConfigurationDto>.Ok(MapToDto(provider)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting proxy provider metrics {Id}", id);
            return StatusCode(500, ApiResponse<ProxyProviderConfigurationDto>.InternalError("Failed to reset proxy provider metrics"));
        }
    }

    [HttpPost("create-defaults")]
    public async Task<ActionResult<ApiResponse<List<ProxyProviderConfigurationDto>>>> CreateDefaultProviders(CancellationToken cancellationToken = default)
    {
        try
        {
            await _configManager.CreateDefaultProxyProvidersAsync(cancellationToken);

            var allProviders = await _configManager.GetAllProxyProvidersAsync(cancellationToken);
            return Ok(ApiResponse<List<ProxyProviderConfigurationDto>>.Ok(allProviders.Select(MapToDto).ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating default proxy provider configurations");
            return StatusCode(500, ApiResponse<List<ProxyProviderConfigurationDto>>.InternalError("Failed to create default proxy provider configurations"));
        }
    }

    private static ProxyProviderConfigurationDto MapToDto(ProxyProviderConfiguration provider)
    {
        return new ProxyProviderConfigurationDto
        {
            Id = provider.Id,
            ProviderType = provider.ProviderType,
            Name = provider.Name,
            IsEnabled = provider.IsEnabled,
            CredentialsConfigKey = provider.CredentialsConfigKey,
            // HasCredentials is derived - credentials are loaded at runtime from IConfiguration
            HasCredentials = !string.IsNullOrEmpty(provider.Username),
            ProxyHost = provider.ProxyHost,
            ProxyPort = provider.ProxyPort,
            Protocol = provider.Protocol,
            Country = provider.Country,
            City = provider.City,
            State = provider.State,
            SessionType = provider.SessionType,
            SessionDurationMinutes = provider.SessionDurationMinutes,
            UseResidential = provider.UseResidential,
            UseDatacenter = provider.UseDatacenter,
            UseMobile = provider.UseMobile,
            MaxRequestsPerMinute = provider.MaxRequestsPerMinute,
            MaxConcurrentConnections = provider.MaxConcurrentConnections,
            ConnectionTimeoutSeconds = provider.ConnectionTimeoutSeconds,
            TotalRequests = provider.TotalRequests,
            SuccessfulRequests = provider.SuccessfulRequests,
            FailedRequests = provider.FailedRequests,
            AverageResponseTimeMs = provider.AverageResponseTimeMs,
            SuccessRate = provider.SuccessRate,
            LastUsedAt = provider.LastUsedAt,
            LastErrorMessage = provider.LastErrorMessage,
            LastErrorAt = provider.LastErrorAt,
            CreatedAt = provider.CreatedAt,
            UpdatedAt = provider.UpdatedAt
        };
    }

}

public class UpdateProxyMetricsRequest
{
    public int RequestCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double AverageResponseTimeMs { get; set; }
    public string? ErrorMessage { get; set; }
}
