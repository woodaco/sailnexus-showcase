using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ImageProcessingConfigurationController : ApiControllerBase
{
    private readonly IImageProcessingConfigurationManager _configurationManager;
    private readonly ILogger<ImageProcessingConfigurationController> _logger;

    public ImageProcessingConfigurationController(
        IImageProcessingConfigurationManager configurationManager,
        ILogger<ImageProcessingConfigurationController> logger)
    {
        _configurationManager = configurationManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ImageProcessingConfigurationDto>>> GetImageProcessingConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.GetImageProcessingConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ImageProcessingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting image processing configuration");
            return StatusCode(500, ApiResponse<ImageProcessingConfigurationDto>.InternalError("Failed to get image processing configuration"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ImageProcessingConfigurationDto>>> UpdateImageProcessingConfiguration([FromBody] UpdateImageProcessingConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.UpdateImageProcessingConfigurationAsync(request, cancellationToken);
            _logger.LogInformation("Image processing configuration updated: StorageType={StorageType}, Quality={Quality}, Format={Format}",
                config.StorageType, config.ImageQuality, config.OutputFormat);
            return Ok(ApiResponse<ImageProcessingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (InvalidOperationException ex)
        {
            // Validation errors
            _logger.LogWarning(ex, "Validation error updating image processing configuration");
            return BadRequest(ApiResponse<ImageProcessingConfigurationDto>.ValidationError(ex.Message, ex.Message.Split(';').ToList()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating image processing configuration");
            return StatusCode(500, ApiResponse<ImageProcessingConfigurationDto>.InternalError("Failed to update image processing configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ImageProcessingConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.ResetImageProcessingConfigurationAsync(cancellationToken);
            _logger.LogInformation("Image processing configuration reset to defaults");
            return Ok(ApiResponse<ImageProcessingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting image processing configuration");
            return StatusCode(500, ApiResponse<ImageProcessingConfigurationDto>.InternalError("Failed to reset image processing configuration"));
        }
    }

    private static ImageProcessingConfigurationDto MapToDto(ImageProcessingConfiguration config)
    {
        return new ImageProcessingConfigurationDto
        {
            Id = config.Id,
            // Storage Configuration
            StorageType = config.StorageType,
            LocalImagePath = config.LocalImagePath,
            LocalImageUrl = config.LocalImageUrl,
            ProcessedImagePath = config.ProcessedImagePath,
            ProcessedImageUrl = config.ProcessedImageUrl,
            CdnBaseUrl = config.CdnBaseUrl,
            // Azure Blob Storage Configuration
            AzureConnectionString = config.AzureConnectionString,
            AzureContainerName = config.AzureContainerName,
            // Amazon S3 Configuration
            AwsAccessKeyId = config.AwsAccessKeyId,
            AwsSecretAccessKey = config.AwsSecretAccessKey,
            AwsRegion = config.AwsRegion,
            AwsBucketName = config.AwsBucketName,
            // Google Cloud Storage Configuration
            GcsProjectId = config.GcsProjectId,
            GcsBucketName = config.GcsBucketName,
            GcsServiceAccountJson = config.GcsServiceAccountJson,
            // Upload Configuration
            MaxConcurrentUploads = config.MaxConcurrentUploads,
            MaxImageSizeBytes = config.MaxImageSizeBytes,
            MaxConcurrentProcessing = config.MaxConcurrentProcessing,
            ImageQuality = config.ImageQuality,
            OutputFormat = config.OutputFormat,
            WatermarkText = config.WatermarkText,
            EnableAutoProcessing = config.EnableAutoProcessing,
            BackgroundProcessingInterval = config.BackgroundProcessingInterval,
            BackgroundBatchSize = config.BackgroundBatchSize,
            MaxConcurrentDownloads = config.MaxConcurrentDownloads,
            ImageDownloadTimeout = config.ImageDownloadTimeout,
            ImageDownloadRetryAttempts = config.ImageDownloadRetryAttempts,
            VisionAnalysisModel = config.VisionAnalysisModel,
            MaxConcurrentVisionAnalysis = config.MaxConcurrentVisionAnalysis,
            VisionAnalysisTimeout = config.VisionAnalysisTimeout,
            AutoSetPrimaryImage = config.AutoSetPrimaryImage,
            AutoReorderImages = config.AutoReorderImages,
            MinQualityScore = config.MinQualityScore,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt,
            UpdatedBy = config.UpdatedBy
        };
    }
}
