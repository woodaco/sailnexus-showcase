using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Constants;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Supported storage provider types for image storage.
/// Implemented: Local, Azure, S3, GCS
/// </summary>
public enum ImageStorageType
{
    /// <summary>
    /// Store images on the local file system.
    /// </summary>
    Local,

    /// <summary>
    /// Store images in Azure Blob Storage.
    /// Requires AzureStorage connection string in appsettings.
    /// </summary>
    Azure,

    /// <summary>
    /// Store images in Amazon S3.
    /// Requires AWS:AccessKeyId, AWS:SecretAccessKey, AWS:Region, and AWS:BucketName in appsettings.
    /// </summary>
    S3,

    /// <summary>
    /// Store images in Google Cloud Storage.
    /// Requires GCS:ProjectId, GCS:BucketName, and GOOGLE_APPLICATION_CREDENTIALS env var in appsettings.
    /// </summary>
    GCS
}

/// <summary>
/// Supported output formats for processed images.
/// </summary>
public enum ImageOutputFormat
{
    /// <summary>
    /// WebP format - modern, efficient compression with transparency support.
    /// </summary>
    WebP,

    /// <summary>
    /// JPEG format - widely compatible, good for photographs.
    /// </summary>
    Jpeg,

    /// <summary>
    /// PNG format - lossless compression with transparency support.
    /// </summary>
    Png,

    /// <summary>
    /// AVIF format - next-generation format with excellent compression.
    /// </summary>
    Avif
}

/// <summary>
/// System-wide configuration for image processing, storage, and analysis.
/// Controls how boat listing images are downloaded, processed, stored, and analyzed.
/// </summary>
public class ImageProcessingConfiguration
{
    /// <summary>
    /// Unique identifier for this configuration.
    /// </summary>
    [Key]
    public int Id { get; set; }

    #region Storage Configuration

    /// <summary>
    /// The storage provider type for images.
    /// Determines where original and processed images are stored.
    /// Options: Local, Azure, S3, GCS
    /// </summary>
    [MaxLength(20)]
    public string StorageType { get; set; } = "Local";

    /// <summary>
    /// Local file system path for storing original images.
    /// Only used when StorageType is "Local".
    /// </summary>
    [MaxLength(500)]
    public string LocalImagePath { get; set; } = "wwwroot/images";

    /// <summary>
    /// Public URL prefix for serving original images.
    /// Used to construct URLs for client-side image loading.
    /// </summary>
    [MaxLength(500)]
    public string LocalImageUrl { get; set; } = "/images";

    /// <summary>
    /// Local file system path for storing processed/optimized images.
    /// Only used when StorageType is "Local".
    /// </summary>
    [MaxLength(500)]
    public string ProcessedImagePath { get; set; } = "wwwroot/images/processed";

    /// <summary>
    /// Public URL prefix for serving processed images.
    /// Used to construct URLs for client-side optimized image loading.
    /// </summary>
    [MaxLength(500)]
    public string ProcessedImageUrl { get; set; } = "/images/processed";

    /// <summary>
    /// CDN base URL for serving images via CDN.
    /// Leave empty to serve directly from storage provider.
    /// </summary>
    [MaxLength(500)]
    public string CdnBaseUrl { get; set; } = "";

    #endregion

    #region Azure Blob Storage Configuration

    /// <summary>
    /// Azure Blob Storage container name (not sensitive).
    /// </summary>
    [MaxLength(100)]
    public string? AzureContainerName { get; set; }

    /// <summary>
    /// Runtime-populated Azure connection string from IConfiguration. NOT stored in DB.
    /// Loaded from ImageStorage:Azure:ConnectionString in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? AzureConnectionString { get; set; }

    #endregion

    #region Amazon S3 Configuration

    /// <summary>
    /// AWS Region for S3 (e.g., us-east-1, eu-west-1). Not sensitive.
    /// </summary>
    [MaxLength(50)]
    public string AwsRegion { get; set; } = "us-east-1";

    /// <summary>
    /// AWS S3 Bucket Name. Not sensitive.
    /// Required when StorageType is "S3".
    /// </summary>
    [MaxLength(255)]
    public string? AwsBucketName { get; set; }

    /// <summary>
    /// Runtime-populated AWS Access Key ID from IConfiguration. NOT stored in DB.
    /// Loaded from ImageStorage:S3:AccessKeyId in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? AwsAccessKeyId { get; set; }

    /// <summary>
    /// Runtime-populated AWS Secret Access Key from IConfiguration. NOT stored in DB.
    /// Loaded from ImageStorage:S3:SecretAccessKey in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? AwsSecretAccessKey { get; set; }

    #endregion

    #region Google Cloud Storage Configuration

    /// <summary>
    /// Google Cloud Project ID. Not sensitive.
    /// Required when StorageType is "GCS".
    /// </summary>
    [MaxLength(255)]
    public string? GcsProjectId { get; set; }

    /// <summary>
    /// Google Cloud Storage Bucket Name. Not sensitive.
    /// Required when StorageType is "GCS".
    /// </summary>
    [MaxLength(255)]
    public string? GcsBucketName { get; set; }

    /// <summary>
    /// Runtime-populated GCS Service Account JSON from IConfiguration. NOT stored in DB.
    /// Loaded from ImageStorage:GCS:ServiceAccountJson in .env/appsettings.
    /// </summary>
    [NotMapped]
    public string? GcsServiceAccountJson { get; set; }

    #endregion

    #region Upload Configuration

    /// <summary>
    /// Maximum number of concurrent image uploads allowed.
    /// Higher values increase throughput but use more resources.
    /// </summary>
    public int MaxConcurrentUploads { get; set; } = 5;

    /// <summary>
    /// Maximum allowed size for a single image upload in bytes.
    /// Default is 50MB (52428800 bytes).
    /// </summary>
    public long MaxImageSizeBytes { get; set; } = 52428800;

    #endregion

    #region Processing Configuration

    /// <summary>
    /// Maximum number of concurrent image processing operations.
    /// Controls CPU/memory usage during batch processing.
    /// </summary>
    public int MaxConcurrentProcessing { get; set; } = 3;

    /// <summary>
    /// Quality level for processed images (1-100).
    /// Higher values produce better quality but larger files.
    /// Recommended range: 75-90 for web use.
    /// </summary>
    [Range(1, 100)]
    public int ImageQuality { get; set; } = 85;

    /// <summary>
    /// Output format for processed images.
    /// WebP recommended for best size/quality ratio.
    /// Options: webp, jpeg, png, avif
    /// </summary>
    [MaxLength(10)]
    public string OutputFormat { get; set; } = "webp";

    /// <summary>
    /// Text to overlay on images as a watermark.
    /// Set to empty string to disable watermarking.
    /// </summary>
    [MaxLength(200)]
    public string WatermarkText { get; set; } = "SailNexus.com";

    /// <summary>
    /// Whether to automatically process images when they are uploaded.
    /// When false, images must be manually triggered for processing.
    /// </summary>
    public bool EnableAutoProcessing { get; set; } = true;

    #endregion

    #region Background Processing Configuration

    /// <summary>
    /// Interval in seconds between background processing job runs.
    /// Controls how frequently the system checks for unprocessed images.
    /// </summary>
    public int BackgroundProcessingInterval { get; set; } = 30;

    /// <summary>
    /// Number of images to process in each background batch.
    /// Larger batches are more efficient but use more memory.
    /// </summary>
    public int BackgroundBatchSize { get; set; } = 10;

    #endregion

    #region Download Configuration

    /// <summary>
    /// Maximum number of concurrent image downloads from external sources.
    /// Used when scraping boat listings with images.
    /// </summary>
    public int MaxConcurrentDownloads { get; set; } = 5;

    /// <summary>
    /// Timeout in seconds for downloading a single image from an external source.
    /// </summary>
    public int ImageDownloadTimeout { get; set; } = 30;

    /// <summary>
    /// Number of retry attempts for failed image downloads.
    /// Includes exponential backoff between attempts.
    /// </summary>
    public int ImageDownloadRetryAttempts { get; set; } = 3;

    #endregion

    #region URL Validation Configuration

    /// <summary>
    /// Whether to validate image URLs with HEAD requests before downloading.
    /// Helps avoid wasted downloads of broken or invalid image URLs.
    /// </summary>
    public bool EnableUrlValidation { get; set; } = true;

    /// <summary>
    /// Timeout in seconds for URL validation HEAD requests.
    /// Should be short to avoid slowing down the download process.
    /// </summary>
    public int UrlValidationTimeout { get; set; } = 4;

    /// <summary>
    /// Maximum number of concurrent URL validation requests.
    /// Higher values validate faster but use more connections.
    /// </summary>
    public int MaxConcurrentValidation { get; set; } = 10;

    /// <summary>
    /// Whether to allow download when URL validation times out.
    /// When true, timeout is treated as "maybe valid" and download proceeds.
    /// When false, timeout is treated as invalid and URL is skipped.
    /// </summary>
    public bool AllowDownloadOnValidationTimeout { get; set; } = true;

    #endregion

    #region Vision Analysis Configuration

    /// <summary>
    /// The local LLM model to use for vision-based image analysis.
    /// Used for extracting boat details and quality assessment.
    /// Examples: qwen3.5:9b, deepseek-ocr:latest
    /// </summary>
    [MaxLength(100)]
    public string VisionAnalysisModel { get; set; } = LlmDefaults.VisionModelName;

    /// <summary>
    /// Maximum number of concurrent vision analysis operations.
    /// Limited by GPU memory and LLM server capacity.
    /// </summary>
    public int MaxConcurrentVisionAnalysis { get; set; } = 2;

    /// <summary>
    /// Timeout in seconds for a single vision analysis request.
    /// Vision models can be slow; allow sufficient time.
    /// </summary>
    public int VisionAnalysisTimeout { get; set; } = 60;

    #endregion

    #region Image Quality and Ordering

    /// <summary>
    /// Whether to automatically set the highest-quality image as the primary listing image.
    /// Uses vision analysis quality scores to determine best image.
    /// </summary>
    public bool AutoSetPrimaryImage { get; set; } = true;

    /// <summary>
    /// Whether to automatically reorder images based on quality and content scores.
    /// Places best images first for optimal listing presentation.
    /// </summary>
    public bool AutoReorderImages { get; set; } = true;

    /// <summary>
    /// Minimum quality score (0-100) for an image to be kept.
    /// Images below this threshold may be flagged for review or removal.
    /// </summary>
    [Range(0, 100)]
    public int MinQualityScore { get; set; } = 30;

    #endregion

    #region Audit Fields

    /// <summary>
    /// Timestamp when this configuration was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp when this configuration was last updated.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Username or identifier of who last updated this configuration.
    /// </summary>
    [MaxLength(100)]
    public string? UpdatedBy { get; set; }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Gets the parsed storage type as an enum value.
    /// </summary>
    /// <returns>The ImageStorageType enum value.</returns>
    [NotMapped]
    public ImageStorageType StorageTypeEnum =>
        Enum.TryParse<ImageStorageType>(StorageType, true, out var result)
            ? result
            : ImageStorageType.Local;

    /// <summary>
    /// Gets the parsed output format as an enum value.
    /// </summary>
    /// <returns>The ImageOutputFormat enum value.</returns>
    [NotMapped]
    public ImageOutputFormat OutputFormatEnum =>
        Enum.TryParse<ImageOutputFormat>(OutputFormat, true, out var result)
            ? result
            : ImageOutputFormat.WebP;

    /// <summary>
    /// Validates the configuration and returns any validation errors.
    /// </summary>
    /// <returns>A list of validation error messages, empty if valid.</returns>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (MaxConcurrentUploads < 1 || MaxConcurrentUploads > 50)
            errors.Add("MaxConcurrentUploads must be between 1 and 50.");

        if (MaxConcurrentProcessing < 1 || MaxConcurrentProcessing > 20)
            errors.Add("MaxConcurrentProcessing must be between 1 and 20.");

        if (ImageQuality < 1 || ImageQuality > 100)
            errors.Add("ImageQuality must be between 1 and 100.");

        if (MaxImageSizeBytes < 1024 || MaxImageSizeBytes > 524288000) // 1KB to 500MB
            errors.Add("MaxImageSizeBytes must be between 1KB and 500MB.");

        if (BackgroundProcessingInterval < 5 || BackgroundProcessingInterval > 3600)
            errors.Add("BackgroundProcessingInterval must be between 5 seconds and 1 hour.");

        if (BackgroundBatchSize < 1 || BackgroundBatchSize > 100)
            errors.Add("BackgroundBatchSize must be between 1 and 100.");

        if (ImageDownloadTimeout < 5 || ImageDownloadTimeout > 300)
            errors.Add("ImageDownloadTimeout must be between 5 and 300 seconds.");

        if (ImageDownloadRetryAttempts < 0 || ImageDownloadRetryAttempts > 10)
            errors.Add("ImageDownloadRetryAttempts must be between 0 and 10.");

        if (MaxConcurrentVisionAnalysis < 1 || MaxConcurrentVisionAnalysis > 10)
            errors.Add("MaxConcurrentVisionAnalysis must be between 1 and 10.");

        if (VisionAnalysisTimeout < 10 || VisionAnalysisTimeout > 600)
            errors.Add("VisionAnalysisTimeout must be between 10 and 600 seconds.");

        if (MinQualityScore < 0 || MinQualityScore > 100)
            errors.Add("MinQualityScore must be between 0 and 100.");

        if (UrlValidationTimeout < 1 || UrlValidationTimeout > 30)
            errors.Add("UrlValidationTimeout must be between 1 and 30 seconds.");

        if (MaxConcurrentValidation < 1 || MaxConcurrentValidation > 50)
            errors.Add("MaxConcurrentValidation must be between 1 and 50.");

        if (!Enum.TryParse<ImageStorageType>(StorageType, true, out var storageType))
            errors.Add($"Invalid StorageType: {StorageType}. Valid options: Local, Azure, S3, GCS (Amazon S3, Google Cloud Storage).");

        if (!Enum.TryParse<ImageOutputFormat>(OutputFormat, true, out _))
            errors.Add($"Invalid OutputFormat: {OutputFormat}. Valid options: webp, jpeg, png, avif.");

        // Validate cloud storage credentials based on storage type
        switch (storageType)
        {
            case ImageStorageType.Azure:
                if (string.IsNullOrWhiteSpace(AzureConnectionString))
                    errors.Add("Azure connection string is required when using Azure storage.");
                break;

            case ImageStorageType.S3:
                if (string.IsNullOrWhiteSpace(AwsAccessKeyId))
                    errors.Add("AWS Access Key ID is required when using S3 storage.");
                if (string.IsNullOrWhiteSpace(AwsSecretAccessKey))
                    errors.Add("AWS Secret Access Key is required when using S3 storage.");
                if (string.IsNullOrWhiteSpace(AwsBucketName))
                    errors.Add("AWS S3 Bucket Name is required when using S3 storage.");
                if (string.IsNullOrWhiteSpace(AwsRegion))
                    errors.Add("AWS Region is required when using S3 storage.");
                break;

            case ImageStorageType.GCS:
                if (string.IsNullOrWhiteSpace(GcsBucketName))
                    errors.Add("GCS Bucket Name is required when using GCS storage.");
                if (string.IsNullOrWhiteSpace(GcsServiceAccountJson) && string.IsNullOrWhiteSpace(GcsProjectId))
                    errors.Add("GCS Service Account JSON or Project ID is required when using GCS storage.");
                break;
        }

        return errors;
    }

    /// <summary>
    /// Creates a default configuration with sensible values.
    /// </summary>
    /// <returns>A new ImageProcessingConfiguration with default values.</returns>
    public static ImageProcessingConfiguration CreateDefault()
    {
        return new ImageProcessingConfiguration
        {
            StorageType = "Local",
            LocalImagePath = "wwwroot/images",
            LocalImageUrl = "/images",
            ProcessedImagePath = "wwwroot/images/processed",
            ProcessedImageUrl = "/images/processed",
            CdnBaseUrl = "",
            // Azure defaults
            AzureConnectionString = null,
            AzureContainerName = null,
            // AWS S3 defaults
            AwsAccessKeyId = null,
            AwsSecretAccessKey = null,
            AwsRegion = "us-east-1",
            AwsBucketName = null,
            // GCS defaults
            GcsProjectId = null,
            GcsBucketName = null,
            GcsServiceAccountJson = null,
            // Upload
            MaxConcurrentUploads = 5,
            MaxConcurrentProcessing = 3,
            ImageQuality = 85,
            OutputFormat = "webp",
            WatermarkText = "SailNexus.com",
            EnableAutoProcessing = true,
            BackgroundProcessingInterval = 30,
            BackgroundBatchSize = 10,
            MaxConcurrentDownloads = 5,
            MaxImageSizeBytes = 52428800, // 50MB
            ImageDownloadTimeout = 30,
            ImageDownloadRetryAttempts = 3,
            // URL Validation
            EnableUrlValidation = true,
            UrlValidationTimeout = 4,
            MaxConcurrentValidation = 10,
            AllowDownloadOnValidationTimeout = true,
            // Vision Analysis
            VisionAnalysisModel = LlmDefaults.VisionModelName,
            MaxConcurrentVisionAnalysis = 2,
            VisionAnalysisTimeout = 60,
            AutoSetPrimaryImage = true,
            AutoReorderImages = true,
            MinQualityScore = 30,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    #endregion
}
