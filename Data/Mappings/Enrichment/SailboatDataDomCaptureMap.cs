#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Enrichment;

namespace SailNexus.Data.Mappings.Enrichment;

public class SailboatDataDomCaptureMap : IEntityTypeConfiguration<SailboatDataDomCapture>
{
    public void Configure(EntityTypeBuilder<SailboatDataDomCapture> builder)
    {
        builder.ToTable("SailboatDataDomCaptures");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        // Source information
        builder.Property(x => x.Url)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.Domain)
               .HasMaxLength(100)
               .HasDefaultValue("sailboatdata.com");

        builder.Property(x => x.PageTitle)
               .HasMaxLength(500);

        // Full page capture
        builder.Property(x => x.FullHtmlBase64)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ScreenshotBase64)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ThumbnailBase64)
               .HasColumnType("nvarchar(max)");

        // Viewport
        builder.Property(x => x.ViewportWidth)
               .IsRequired()
               .HasDefaultValue(1920);

        builder.Property(x => x.ViewportHeight)
               .IsRequired()
               .HasDefaultValue(1080);

        builder.Property(x => x.ScrollX)
               .IsRequired()
               .HasDefaultValue(0);

        builder.Property(x => x.ScrollY)
               .IsRequired()
               .HasDefaultValue(0);

        // Compression
        builder.Property(x => x.CompressionType)
               .HasMaxLength(20)
               .HasDefaultValue("gzip");

        builder.Property(x => x.OriginalSize)
               .IsRequired()
               .HasDefaultValue(0);

        builder.Property(x => x.CompressedSize)
               .IsRequired()
               .HasDefaultValue(0);

        // Extracted elements
        builder.Property(x => x.ExtractedElementsJson)
               .HasColumnType("nvarchar(max)");

        // Timestamps
        builder.Property(x => x.CapturedAt)
               .IsRequired();

        // Indexes
        builder.HasIndex(x => x.Url)
               .HasDatabaseName("IX_SailboatDataDomCaptures_Url");

        builder.HasIndex(x => x.CapturedAt)
               .HasDatabaseName("IX_SailboatDataDomCaptures_CapturedAt");

        // Relationships configured in SailboatDataMatchMap
    }
}
