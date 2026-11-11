using SailNexus.Constants;

namespace SailNexus.DTOs.Configuration;

public class ImageProcessingConfigurationDto
{
    public int Id { get; set; }

    // Storage Configuration
    public string StorageType { get; set; } = "Local";
    public string LocalImagePath { get; set; } = "wwwroot/images";
    public string LocalImageUrl { get; set; } = "/images";
    public string ProcessedImagePath { get; set; } = "wwwroot/images/processed";
    public string ProcessedImageUrl { get; set; } = "/images/processed";
    public string CdnBaseUrl { get; set; } = "";

    // Azure Blob Storage Configuration
    public string? AzureConnectionString { get; set; }
    public string? AzureContainerName { get; set; }

    // Amazon S3 Configuration
    public string? AwsAccessKeyId { get; set; }
    public string? AwsSecretAccessKey { get; set; }
    public string AwsRegion { get; set; } = "us-east-1";
    public string? AwsBucketName { get; set; }

    // Google Cloud Storage Configuration
    public string? GcsProjectId { get; set; }
    public string? GcsBucketName { get; set; }
    public string? GcsServiceAccountJson { get; set; }

    // Upload Configuration
    public int MaxConcurrentUploads { get; set; } = 5;
    public long MaxImageSizeBytes { get; set; } = 52428800;

    // Processing Configuration
    public int MaxConcurrentProcessing { get; set; } = 3;
    public int ImageQuality { get; set; } = 85;
    public string OutputFormat { get; set; } = "webp";
    public string WatermarkText { get; set; } = "SailNexus.com";
    public bool EnableAutoProcessing { get; set; } = true;

    // Background Processing Configuration
    public int BackgroundProcessingInterval { get; set; } = 30;
    public int BackgroundBatchSize { get; set; } = 10;

    // Download Configuration
    public int MaxConcurrentDownloads { get; set; } = 5;
    public int ImageDownloadTimeout { get; set; } = 30;
    public int ImageDownloadRetryAttempts { get; set; } = 3;

    // URL Validation Configuration
    public bool EnableUrlValidation { get; set; } = true;
    public int UrlValidationTimeout { get; set; } = 4;
    public int MaxConcurrentValidation { get; set; } = 10;
    public bool AllowDownloadOnValidationTimeout { get; set; } = true;

    // Vision Analysis Configuration
    public string VisionAnalysisModel { get; set; } = LlmDefaults.VisionModelName;
    public int MaxConcurrentVisionAnalysis { get; set; } = 2;
    public int VisionAnalysisTimeout { get; set; } = 60;

    // Image Quality and Ordering
    public bool AutoSetPrimaryImage { get; set; } = true;
    public bool AutoReorderImages { get; set; } = true;
    public int MinQualityScore { get; set; } = 30;

    // Audit Fields
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

/// <summary>
/// Request DTO for updating image processing configuration.
/// </summary>
public class UpdateImageProcessingConfigurationRequest
{
    // Storage Configuration
    public string? StorageType { get; set; }
    public string? LocalImagePath { get; set; }
    public string? LocalImageUrl { get; set; }
    public string? ProcessedImagePath { get; set; }
    public string? ProcessedImageUrl { get; set; }
    public string? CdnBaseUrl { get; set; }

    // Azure Blob Storage Configuration
    public string? AzureConnectionString { get; set; }
    public string? AzureContainerName { get; set; }

    // Amazon S3 Configuration
    public string? AwsAccessKeyId { get; set; }
    public string? AwsSecretAccessKey { get; set; }
    public string? AwsRegion { get; set; }
    public string? AwsBucketName { get; set; }

    // Google Cloud Storage Configuration
    public string? GcsProjectId { get; set; }
    public string? GcsBucketName { get; set; }
    public string? GcsServiceAccountJson { get; set; }

    // Upload Configuration
    public int? MaxConcurrentUploads { get; set; }
    public long? MaxImageSizeBytes { get; set; }

    // Processing Configuration
    public int? MaxConcurrentProcessing { get; set; }
    public int? ImageQuality { get; set; }
    public string? OutputFormat { get; set; }
    public string? WatermarkText { get; set; }
    public bool? EnableAutoProcessing { get; set; }

    // Background Processing Configuration
    public int? BackgroundProcessingInterval { get; set; }
    public int? BackgroundBatchSize { get; set; }

    // Download Configuration
    public int? MaxConcurrentDownloads { get; set; }
    public int? ImageDownloadTimeout { get; set; }
    public int? ImageDownloadRetryAttempts { get; set; }

    // URL Validation Configuration
    public bool? EnableUrlValidation { get; set; }
    public int? UrlValidationTimeout { get; set; }
    public int? MaxConcurrentValidation { get; set; }
    public bool? AllowDownloadOnValidationTimeout { get; set; }

    // Vision Analysis Configuration
    public string? VisionAnalysisModel { get; set; }
    public int? MaxConcurrentVisionAnalysis { get; set; }
    public int? VisionAnalysisTimeout { get; set; }

    // Image Quality and Ordering
    public bool? AutoSetPrimaryImage { get; set; }
    public bool? AutoReorderImages { get; set; }
    public int? MinQualityScore { get; set; }
}
