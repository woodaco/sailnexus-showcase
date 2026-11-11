using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Admin + Python endpoints for the anti-bot configuration (AntiBotConfiguration
/// single-row table) and the persistent domain strategy learnings
/// (DomainStrategyCaches). All knobs are DB-driven — nothing in the
/// scraper code should hard-code timeouts, delays, UAs, or domain lists.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class AntiBotConfigurationController : ApiControllerBase
{
    private readonly IAntiBotConfigurationManager _configManager;
    private readonly ILogger<AntiBotConfigurationController> _logger;

    public AntiBotConfigurationController(
        IAntiBotConfigurationManager configManager,
        ILogger<AntiBotConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AntiBotConfigurationDto>>> GetAntiBotConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetAntiBotConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<AntiBotConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting anti-bot configuration");
            return StatusCode(500, ApiResponse<AntiBotConfigurationDto>.InternalError("Failed to get anti-bot configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<AntiBotConfigurationDto>>> UpdateAntiBotConfiguration(
        [FromBody] UpdateAntiBotConfigurationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateAntiBotConfigurationAsync(request, cancellationToken);
            return Ok(ApiResponse<AntiBotConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating anti-bot configuration");
            return StatusCode(500, ApiResponse<AntiBotConfigurationDto>.InternalError("Failed to update anti-bot configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<AntiBotConfigurationDto>>> ResetAntiBotConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetAntiBotConfigurationToDefaultsAsync(cancellationToken);
            return Ok(ApiResponse<AntiBotConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting anti-bot configuration");
            return StatusCode(500, ApiResponse<AntiBotConfigurationDto>.InternalError("Failed to reset anti-bot configuration"));
        }
    }

    [HttpGet("domain-strategies")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ApiResponse<PagedResult<DomainStrategyCacheDto>>>> GetDomainStrategies(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var strategies = await _configManager.GetDomainStrategiesAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<DomainStrategyCacheDto>>.Ok(strategies.Select(MapStrategyToDto).ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing domain strategies");
            return StatusCode(500, ApiResponse<PagedResult<DomainStrategyCacheDto>>.InternalError("Failed to list domain strategies"));
        }
    }

    [HttpPost("domain-strategies")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<DomainStrategyCacheDto>> UpsertDomainStrategy(
        [FromBody] UpsertDomainStrategyCacheRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var entry = await _configManager.UpsertDomainStrategyAsync(request, cancellationToken);
            return Ok(MapStrategyToDto(entry));
        }
        catch (ArgumentException aex)
        {
            return BadRequest(new { error = aex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error upserting domain strategy");
            return StatusCode(500, new { error = "Failed to upsert domain strategy" });
        }
    }

    [HttpDelete("domain-strategies")]
    public async Task<ActionResult<ApiResponse<ClearStrategiesResponse>>> ClearAllDomainStrategies(CancellationToken cancellationToken = default)
    {
        try
        {
            var count = await _configManager.ClearAllDomainStrategiesAsync(cancellationToken);
            return Ok(ApiResponse<ClearStrategiesResponse>.Ok(new ClearStrategiesResponse(count, null)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing domain strategies");
            return StatusCode(500, ApiResponse<ClearStrategiesResponse>.InternalError("Failed to clear domain strategies"));
        }
    }

    [HttpDelete("domain-strategies/proxy/{proxyId:int}")]
    public async Task<ActionResult<ApiResponse<ClearStrategiesResponse>>> ClearDomainStrategiesForProxy(int proxyId, CancellationToken cancellationToken = default)
    {
        try
        {
            var count = await _configManager.ClearDomainStrategiesForProxyAsync(proxyId, cancellationToken);
            return Ok(ApiResponse<ClearStrategiesResponse>.Ok(new ClearStrategiesResponse(count, proxyId)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing domain strategies for proxy {ProxyId}", proxyId);
            return StatusCode(500, ApiResponse<ClearStrategiesResponse>.InternalError("Failed to clear domain strategies for proxy"));
        }
    }

    private static AntiBotConfigurationDto MapToDto(AntiBotConfiguration config)
    {
        return new AntiBotConfigurationDto
        {
            Id = config.Id,
            DefaultFetchStrategy = config.DefaultFetchStrategy,
            EnableSessionWarmup = config.EnableSessionWarmup,
            WarmupTimeoutMs = config.WarmupTimeoutMs,
            SessionTtlSeconds = config.SessionTtlSeconds,
            MaxSessionsPerDomain = config.MaxSessionsPerDomain,
            RateLimitMinDelayMs = config.RateLimitMinDelayMs,
            RateLimitMaxDelayMs = config.RateLimitMaxDelayMs,
            RateLimitMaxConcurrentPerDomain = config.RateLimitMaxConcurrentPerDomain,
            CircuitBreakerOpenSeconds = config.CircuitBreakerOpenSeconds,
            CircuitBreakerBotDetectionOpenSeconds = config.CircuitBreakerBotDetectionOpenSeconds,
            CircuitBreakerGeoBlockOpenSeconds = config.CircuitBreakerGeoBlockOpenSeconds,
            CircuitBreakerCloudflareOpenSeconds = config.CircuitBreakerCloudflareOpenSeconds,
            CircuitBreakerRateLimitOpenSeconds = config.CircuitBreakerRateLimitOpenSeconds,
            StrategyLearnerTtlSeconds = config.StrategyLearnerTtlSeconds,
            FetchTimeoutBaseMs = config.FetchTimeoutBaseMs,
            FetchTimeoutCapMs = config.FetchTimeoutCapMs,
            FetchHttpBufferMs = config.FetchHttpBufferMs,
            DirectHttpConnectTimeoutMs = config.DirectHttpConnectTimeoutMs,
            FlareSolverrCreateSessionTimeoutMs = config.FlareSolverrCreateSessionTimeoutMs,
            FlareSolverrDestroySessionTimeoutMs = config.FlareSolverrDestroySessionTimeoutMs,
            FlareSolverrListSessionsTimeoutMs = config.FlareSolverrListSessionsTimeoutMs,
            FlareSolverrHealthCheckTimeoutMs = config.FlareSolverrHealthCheckTimeoutMs,
            SessionCleanupIntervalSeconds = config.SessionCleanupIntervalSeconds,
            CircuitBreakerGenericFailureThreshold = config.CircuitBreakerGenericFailureThreshold,
            CircuitBreakerCloudflareFailureThreshold = config.CircuitBreakerCloudflareFailureThreshold,
            CircuitBreakerBotDetectionFailureThreshold = config.CircuitBreakerBotDetectionFailureThreshold,
            CircuitBreakerGeoBlockFailureThreshold = config.CircuitBreakerGeoBlockFailureThreshold,
            CircuitBreakerRateLimitFailureThreshold = config.CircuitBreakerRateLimitFailureThreshold,
            DomainTimeoutMultipliersJson = config.DomainTimeoutMultipliersJson,
            ProtectedDomainsJson = config.ProtectedDomainsJson,
            DomainProxyRequirementsJson = config.DomainProxyRequirementsJson,
            CurrentChromeUaWindows = config.CurrentChromeUaWindows,
            CurrentChromeUaMac = config.CurrentChromeUaMac,
            CurrentFirefoxUaWindows = config.CurrentFirefoxUaWindows,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }

    private static DomainStrategyCacheDto MapStrategyToDto(DomainStrategyCache entry)
    {
        return new DomainStrategyCacheDto
        {
            Domain = entry.Domain,
            NeedsFlareSolverr = entry.NeedsFlareSolverr,
            UseProxy = entry.UseProxy,
            LastProxyId = entry.LastProxyId,
            SuccessCount = entry.SuccessCount,
            FailureCount = entry.FailureCount,
            LastSuccessAt = entry.LastSuccessAt,
            UpdatedAt = entry.UpdatedAt
        };
    }
}

public record ClearStrategiesResponse(int Cleared, int? ProxyId);
