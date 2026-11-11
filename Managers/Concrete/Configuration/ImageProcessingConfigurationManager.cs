using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ImageProcessingConfiguration row — behavior-preserving lift of
/// the image-processing surface from <c>ConfigurationManager.Tooling.cs</c>
/// out of the partial-class god as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ImageProcessingConfigurationManager : IImageProcessingConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ImageProcessingConfigurationManager> _logger;

    public ImageProcessingConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ImageProcessingConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<ImageProcessingConfiguration> GetImageProcessingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ImageProcessingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = ImageProcessingConfiguration.CreateDefault();
            _context.ImageProcessingConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ImageProcessingConfiguration?> GetImageProcessingConfigurationSafeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.ImageProcessingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Image processing config DB query failed - returning null");
            return null;
        }
    }

    public async Task<ImageProcessingConfiguration> UpdateImageProcessingConfigurationAsync(UpdateImageProcessingConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.ImageProcessingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ImageProcessingConfiguration { CreatedAt = DateTime.UtcNow };
            _context.ImageProcessingConfigurations.Add(config);
        }

        // Update only provided fields - Storage Configuration
        if (request.StorageType != null) config.StorageType = request.StorageType;
        if (request.LocalImagePath != null) config.LocalImagePath = request.LocalImagePath;
        if (request.LocalImageUrl != null) config.LocalImageUrl = request.LocalImageUrl;
        if (request.ProcessedImagePath != null) config.ProcessedImagePath = request.ProcessedImagePath;
        if (request.ProcessedImageUrl != null) config.ProcessedImageUrl = request.ProcessedImageUrl;
        if (request.CdnBaseUrl != null) config.CdnBaseUrl = request.CdnBaseUrl;

        // Azure Blob Storage Configuration
        if (request.AzureConnectionString != null) config.AzureConnectionString = request.AzureConnectionString;
        if (request.AzureContainerName != null) config.AzureContainerName = request.AzureContainerName;

        // Amazon S3 Configuration
        if (request.AwsAccessKeyId != null) config.AwsAccessKeyId = request.AwsAccessKeyId;
        if (request.AwsSecretAccessKey != null) config.AwsSecretAccessKey = request.AwsSecretAccessKey;
        if (request.AwsRegion != null) config.AwsRegion = request.AwsRegion;
        if (request.AwsBucketName != null) config.AwsBucketName = request.AwsBucketName;

        // Google Cloud Storage Configuration
        if (request.GcsProjectId != null) config.GcsProjectId = request.GcsProjectId;
        if (request.GcsBucketName != null) config.GcsBucketName = request.GcsBucketName;
        if (request.GcsServiceAccountJson != null) config.GcsServiceAccountJson = request.GcsServiceAccountJson;

        // Upload Configuration
        if (request.MaxConcurrentUploads.HasValue) config.MaxConcurrentUploads = request.MaxConcurrentUploads.Value;
        if (request.MaxImageSizeBytes.HasValue) config.MaxImageSizeBytes = request.MaxImageSizeBytes.Value;

        // Processing Configuration
        if (request.MaxConcurrentProcessing.HasValue) config.MaxConcurrentProcessing = request.MaxConcurrentProcessing.Value;
        if (request.ImageQuality.HasValue) config.ImageQuality = request.ImageQuality.Value;
        if (request.OutputFormat != null) config.OutputFormat = request.OutputFormat;
        if (request.WatermarkText != null) config.WatermarkText = request.WatermarkText;
        if (request.EnableAutoProcessing.HasValue) config.EnableAutoProcessing = request.EnableAutoProcessing.Value;

        // Background Processing Configuration
        if (request.BackgroundProcessingInterval.HasValue) config.BackgroundProcessingInterval = request.BackgroundProcessingInterval.Value;
        if (request.BackgroundBatchSize.HasValue) config.BackgroundBatchSize = request.BackgroundBatchSize.Value;

        // Download Configuration
        if (request.MaxConcurrentDownloads.HasValue) config.MaxConcurrentDownloads = request.MaxConcurrentDownloads.Value;
        if (request.ImageDownloadTimeout.HasValue) config.ImageDownloadTimeout = request.ImageDownloadTimeout.Value;
        if (request.ImageDownloadRetryAttempts.HasValue) config.ImageDownloadRetryAttempts = request.ImageDownloadRetryAttempts.Value;

        // Vision Analysis Configuration
        if (request.VisionAnalysisModel != null) config.VisionAnalysisModel = request.VisionAnalysisModel;
        if (request.MaxConcurrentVisionAnalysis.HasValue) config.MaxConcurrentVisionAnalysis = request.MaxConcurrentVisionAnalysis.Value;
        if (request.VisionAnalysisTimeout.HasValue) config.VisionAnalysisTimeout = request.VisionAnalysisTimeout.Value;

        // Image Quality and Ordering
        if (request.AutoSetPrimaryImage.HasValue) config.AutoSetPrimaryImage = request.AutoSetPrimaryImage.Value;
        if (request.AutoReorderImages.HasValue) config.AutoReorderImages = request.AutoReorderImages.Value;
        if (request.MinQualityScore.HasValue) config.MinQualityScore = request.MinQualityScore.Value;

        config.UpdatedAt = DateTime.UtcNow;

        // Handle entity state
        var entry = _context.Entry(config);
        if (entry.State == EntityState.Detached)
        {
            _context.ImageProcessingConfigurations.Update(config);
        }
        else
        {
            entry.State = EntityState.Modified;
            entry.Property(c => c.UpdatedAt).IsModified = true;
        }

        var savedCount = await _context.SaveChangesAsync(cancellationToken);

        if (savedCount == 0 && !_context.Database.IsInMemory())
        {
            _logger.LogWarning("UpdateImageProcessingConfiguration: SaveChangesAsync returned 0 - using direct SQL update as fallback.");
            await _context.Database.ExecuteSqlRawAsync(
                "UPDATE ImageProcessingConfigurations SET UpdatedAt = GETUTCDATE() WHERE Id = {0}",
                new object[] { config.Id }, cancellationToken);
        }

        _configProvider.InvalidateCache();

        _logger.LogInformation("Image processing configuration updated: StorageType={StorageType}, Quality={Quality}, Format={Format}",
            config.StorageType, config.ImageQuality, config.OutputFormat);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ImageProcessingConfiguration> ResetImageProcessingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ImageProcessingConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config != null)
        {
            _context.ImageProcessingConfigurations.Remove(config);
        }

        config = ImageProcessingConfiguration.CreateDefault();
        _context.ImageProcessingConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();

        _logger.LogInformation("Image processing configuration reset to defaults");

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }
}
