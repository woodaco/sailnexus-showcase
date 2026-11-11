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
public class QualityThresholdsConfigurationController : ApiControllerBase
{
    private readonly IReliabilityConfigurationManager _configManager;
    private readonly ILogger<QualityThresholdsConfigurationController> _logger;

    public QualityThresholdsConfigurationController(
        IReliabilityConfigurationManager configManager,
        ILogger<QualityThresholdsConfigurationController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<QualityThresholdsConfigurationDto>>> GetQualityThresholdsConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.GetQualityThresholdsConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<QualityThresholdsConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting quality thresholds configuration");
            return StatusCode(500, ApiResponse<QualityThresholdsConfigurationDto>.InternalError("Failed to get quality thresholds configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<QualityThresholdsConfigurationDto>>> UpdateQualityThresholdsConfiguration([FromBody] UpdateQualityThresholdsConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.UpdateQualityThresholdsConfigurationAsync(request, cancellationToken);

            _logger.LogInformation("Quality thresholds configuration updated: SailboatThreshold={SailboatThreshold}, GeneralThreshold={GeneralThreshold}",
                config.SailboatQualityThreshold, config.GeneralQualityThreshold);

            return Ok(ApiResponse<QualityThresholdsConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating quality thresholds configuration");
            return StatusCode(500, ApiResponse<QualityThresholdsConfigurationDto>.InternalError("Failed to update quality thresholds configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<QualityThresholdsConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configManager.ResetQualityThresholdsToDefaultsAsync(cancellationToken);

            _logger.LogInformation("Quality thresholds configuration reset to defaults");

            return Ok(ApiResponse<QualityThresholdsConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting quality thresholds configuration");
            return StatusCode(500, ApiResponse<QualityThresholdsConfigurationDto>.InternalError("Failed to reset quality thresholds configuration"));
        }
    }

    private static QualityThresholdsConfigurationDto MapToDto(QualityThresholdsConfiguration config)
    {
        return new QualityThresholdsConfigurationDto
        {
            Id = config.Id,
            SailboatQualityThreshold = config.SailboatQualityThreshold,
            GeneralQualityThreshold = config.GeneralQualityThreshold,
            BoatListingThreshold = config.BoatListingThreshold,
            YachtListingThreshold = config.YachtListingThreshold,
            MinConfidenceScore = config.MinConfidenceScore,
            ConfidenceValidityThreshold = config.ConfidenceValidityThreshold,
            SuccessRateThreshold = config.SuccessRateThreshold,
            FieldSuccessRateThreshold = config.FieldSuccessRateThreshold,
            ExtractionAutoApprovalThreshold = config.ExtractionAutoApprovalThreshold,
            ExtractionReviewThreshold = config.ExtractionReviewThreshold,
            ExtractionRejectionThreshold = config.ExtractionRejectionThreshold,
            MinimumYear = config.MinimumYear,
            MaximumYear = config.MaximumYear,
            MinPrice = config.MinPrice,
            MaxPrice = config.MaxPrice,
            MinLength = config.MinLength,
            MaxLength = config.MaxLength,
            RequiredFields = config.RequiredFields,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
