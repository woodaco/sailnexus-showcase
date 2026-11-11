using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ImageProcessingConfigurationMap : IEntityTypeConfiguration<ImageProcessingConfiguration>
{
    public void Configure(EntityTypeBuilder<ImageProcessingConfiguration> builder)
    {
        builder.ToTable("ImageProcessingConfigurations");

        builder.HasKey(x => x.Id);

        // Storage Configuration
        builder.Property(x => x.StorageType)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Local");

        builder.Property(x => x.LocalImagePath)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("wwwroot/images");

        builder.Property(x => x.LocalImageUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("/images");

        builder.Property(x => x.ProcessedImagePath)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("wwwroot/images/processed");

        builder.Property(x => x.ProcessedImageUrl)
            .IsRequired()
            .HasMaxLength(500)
            .HasDefaultValue("/images/processed");

        builder.Property(x => x.CdnBaseUrl)
            .HasMaxLength(500)
            .HasDefaultValue("");

        // Azure Blob Storage Configuration
        builder.Property(x => x.AzureContainerName)
            .HasMaxLength(100);

        // Ignore NotMapped property (runtime-loaded from config)
        builder.Ignore(x => x.AzureConnectionString);

        // Amazon S3 Configuration
        builder.Property(x => x.AwsRegion)
            .HasMaxLength(50)
            .HasDefaultValue("us-east-1");

        builder.Property(x => x.AwsBucketName)
            .HasMaxLength(255);

        // Ignore NotMapped properties (runtime-loaded from config)
        builder.Ignore(x => x.AwsAccessKeyId);
        builder.Ignore(x => x.AwsSecretAccessKey);

        // Google Cloud Storage Configuration
        builder.Property(x => x.GcsProjectId)
            .HasMaxLength(255);

        builder.Property(x => x.GcsBucketName)
            .HasMaxLength(255);

        // Ignore NotMapped property (runtime-loaded from config)
        builder.Ignore(x => x.GcsServiceAccountJson);

        // Upload Configuration
        builder.Property(x => x.MaxConcurrentUploads)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.MaxImageSizeBytes)
            .IsRequired()
            .HasDefaultValue(52428800L);

        // Processing Configuration
        builder.Property(x => x.MaxConcurrentProcessing)
            .IsRequired()
            .HasDefaultValue(3);

        builder.Property(x => x.ImageQuality)
            .IsRequired()
            .HasDefaultValue(85);

        builder.Property(x => x.OutputFormat)
            .IsRequired()
            .HasMaxLength(10)
            .HasDefaultValue("webp");

        builder.Property(x => x.WatermarkText)
            .IsRequired()
            .HasMaxLength(200)
            .HasDefaultValue("SailboatNexus.com");

        builder.Property(x => x.EnableAutoProcessing)
            .IsRequired()
            .HasDefaultValue(true);

        // Background Processing Configuration
        builder.Property(x => x.BackgroundProcessingInterval)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.BackgroundBatchSize)
            .IsRequired()
            .HasDefaultValue(10);

        // Download Configuration
        builder.Property(x => x.MaxConcurrentDownloads)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.ImageDownloadTimeout)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.ImageDownloadRetryAttempts)
            .IsRequired()
            .HasDefaultValue(3);

        // Vision Analysis Configuration
        builder.Property(x => x.VisionAnalysisModel)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(LlmDefaults.VisionModelName);

        builder.Property(x => x.MaxConcurrentVisionAnalysis)
            .IsRequired()
            .HasDefaultValue(2);

        builder.Property(x => x.VisionAnalysisTimeout)
            .IsRequired()
            .HasDefaultValue(60);

        // Image Quality and Ordering
        builder.Property(x => x.AutoSetPrimaryImage)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.AutoReorderImages)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.MinQualityScore)
            .IsRequired()
            .HasDefaultValue(30);

        // Audit Fields
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(100);
    }
}
