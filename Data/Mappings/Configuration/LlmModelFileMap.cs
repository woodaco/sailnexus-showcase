using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class LlmModelFileMap : IEntityTypeConfiguration<LlmModelFile>
{
    public void Configure(EntityTypeBuilder<LlmModelFile> builder)
    {
        builder.ToTable("LlmModelFiles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DisplayName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.FileName)
            .IsRequired()
            .HasMaxLength(400);

        builder.Property(x => x.LocalPath)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(x => x.SourceUrl)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(x => x.Sha256)
            .HasMaxLength(128);

        builder.Property(x => x.Architecture)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(string.Empty);

        builder.Property(x => x.Quantization)
            .IsRequired()
            .HasMaxLength(40)
            .HasDefaultValue(string.Empty);

        builder.Property(x => x.License)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(string.Empty);

        builder.Property(x => x.CatalogSlug)
            .HasMaxLength(200);

        builder.Property(x => x.DownloadError)
            .HasMaxLength(2000);

        builder.Property(x => x.Status)
            .HasDefaultValue(ModelDownloadStatus.NotStarted);

        builder.Property(x => x.SupportedCapabilities)
            .HasDefaultValue(LlmModelType.TextGeneration);

        builder.Property(x => x.ProgressPercent)
            .HasPrecision(5, 2);

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(x => x.CatalogSlug)
            .IsUnique()
            .HasFilter("[CatalogSlug] IS NOT NULL")
            .HasDatabaseName("IX_LlmModelFiles_CatalogSlug_Unique");

        builder.HasIndex(x => x.FileName)
            .IsUnique()
            .HasDatabaseName("IX_LlmModelFiles_FileName_Unique");

        builder.HasIndex(x => x.Status)
            .HasDatabaseName("IX_LlmModelFiles_Status");
    }
}
