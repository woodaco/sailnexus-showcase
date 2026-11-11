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
public class ScrapingBehaviorConfigurationController : ApiControllerBase
{
    private readonly IScrapingBehaviorConfigurationManager _configManager;
    private readonly ILogger<ScrapingBehaviorConfigurationController> _logger;

    public ScrapingBehaviorConfigurationController(
        IScrapingBehaviorConfigurationManager configManager,
        ILogger<ScrapingBehaviorConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ScrapingBehaviorConfigurationDto>>> GetScrapingBehaviorConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetScrapingBehaviorConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ScrapingBehaviorConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraping behavior configuration");
            return StatusCode(500, ApiResponse<ScrapingBehaviorConfigurationDto>.InternalError("Failed to get scraping behavior configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ScrapingBehaviorConfigurationDto>>> UpdateScrapingBehaviorConfiguration(
        [FromBody] UpdateScrapingBehaviorConfigurationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateScrapingBehaviorConfigurationAsync(request, cancellationToken);
            _logger.LogInformation(
                "Scraping behavior configuration updated: DefaultPageTimeoutMs={DefaultPageTimeoutMs}, MinRequestDelayMs={MinRequestDelayMs}, MaxRequestDelayMs={MaxRequestDelayMs}",
                config.DefaultPageTimeoutMs, config.MinRequestDelayMs, config.MaxRequestDelayMs);
            return Ok(ApiResponse<ScrapingBehaviorConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraping behavior configuration");
            return StatusCode(500, ApiResponse<ScrapingBehaviorConfigurationDto>.InternalError("Failed to update scraping behavior configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ScrapingBehaviorConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetScrapingBehaviorConfigurationToDefaultsAsync(cancellationToken);
            _logger.LogInformation("Scraping behavior configuration reset to defaults");
            return Ok(ApiResponse<ScrapingBehaviorConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting scraping behavior configuration");
            return StatusCode(500, ApiResponse<ScrapingBehaviorConfigurationDto>.InternalError("Failed to reset scraping behavior configuration"));
        }
    }

    private static ScrapingBehaviorConfigurationDto MapToDto(ScrapingBehaviorConfiguration config)
    {
        return new ScrapingBehaviorConfigurationDto
        {
            Id = config.Id,
            // Page Timeouts
            DefaultPageTimeoutMs = config.DefaultPageTimeoutMs,
            BoatDataPageTimeoutMs = config.BoatDataPageTimeoutMs,
            DiscoveryPageTimeoutMs = config.DiscoveryPageTimeoutMs,
            ListingPageTimeoutMs = config.ListingPageTimeoutMs,
            ShortPageTimeoutMs = config.ShortPageTimeoutMs,
            // Request Delays
            MinRequestDelayMs = config.MinRequestDelayMs,
            MaxRequestDelayMs = config.MaxRequestDelayMs,
            PageNavigationDelayMs = config.PageNavigationDelayMs,
            ShortDelayMs = config.ShortDelayMs,
            DiscoveryDelayMs = config.DiscoveryDelayMs,
            // Template Generation
            TemplateMaxPages = config.TemplateMaxPages,
            TemplateMinDelayMs = config.TemplateMinDelayMs,
            TemplateMaxDelayMs = config.TemplateMaxDelayMs,
            SessionRotationInterval = config.SessionRotationInterval,
            // Performance Defaults
            DefaultRequestsPerMinute = config.DefaultRequestsPerMinute,
            DefaultItemsPerMinute = config.DefaultItemsPerMinute,
            DefaultScrapeTimeSeconds = config.DefaultScrapeTimeSeconds,
            // Data Validation
            MinValidYear = config.MinValidYear,
            MaxValidLength = config.MaxValidLength,
            QualityFlagMissingFieldCount = config.QualityFlagMissingFieldCount,
            QualityFlagMinScore = config.QualityFlagMinScore,
            // Image Handling
            MaxConcurrentImageDownloads = config.MaxConcurrentImageDownloads,
            MaxImageSizeBytes = config.MaxImageSizeBytes,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
