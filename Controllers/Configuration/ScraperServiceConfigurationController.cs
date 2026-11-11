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
public class ScraperServiceConfigurationController : ApiControllerBase
{
    private readonly IScraperServiceConfigurationManager _configManager;
    private readonly ILogger<ScraperServiceConfigurationController> _logger;

    public ScraperServiceConfigurationController(
        IScraperServiceConfigurationManager configManager,
        ILogger<ScraperServiceConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ScraperServiceConfigurationDto>>> GetScraperServiceConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetScraperServiceConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ScraperServiceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper service configuration");
            return StatusCode(500, ApiResponse<ScraperServiceConfigurationDto>.InternalError("Failed to get scraper service configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ScraperServiceConfigurationDto>>> UpdateScraperServiceConfiguration([FromBody] UpdateScraperServiceConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateScraperServiceConfigurationAsync(request, cancellationToken);

            _logger.LogInformation("Scraper service configuration updated: URL={Url}", config.PythonServiceUrl);

            return Ok(ApiResponse<ScraperServiceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper service configuration");
            return StatusCode(500, ApiResponse<ScraperServiceConfigurationDto>.InternalError("Failed to update scraper service configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ScraperServiceConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetScraperServiceToDefaultsAsync(cancellationToken);

            _logger.LogInformation("Scraper service configuration reset to defaults");

            return Ok(ApiResponse<ScraperServiceConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting scraper service configuration");
            return StatusCode(500, ApiResponse<ScraperServiceConfigurationDto>.InternalError("Failed to reset scraper service configuration"));
        }
    }

    private static ScraperServiceConfigurationDto MapToDto(ScraperServiceConfiguration config)
    {
        return new ScraperServiceConfigurationDto
        {
            Id = config.Id,
            PythonServiceUrl = config.PythonServiceUrl,
            PythonServicePort = config.PythonServicePort,
            DelayBetweenRequests = config.DelayBetweenRequests,
            RequestTimeout = config.RequestTimeout,
            RetryAttempts = config.RetryAttempts,
            MaxPagesPerScraper = config.MaxPagesPerScraper,
            MaxDepth = config.MaxDepth,
            MaxListingsToProcess = config.MaxListingsToProcess,
            ScoreThreshold = config.ScoreThreshold,
            RelevanceThreshold = config.RelevanceThreshold,
            SimulateUser = config.SimulateUser,
            Headless = config.Headless,
            RespectRobotsTxt = config.RespectRobotsTxt,
            EnableSessionPersistence = config.EnableSessionPersistence,
            UserAgent = config.UserAgent,
            EnableProxies = config.EnableProxies,
            ProxyProvider = config.ProxyProvider,
            ProxyEndpoint = config.ProxyEndpoint,
            StreamCompressionThresholdBytes = config.StreamCompressionThresholdBytes,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
