using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions;

namespace SailNexus.Data.Mappings.Extractions;

public class DomReplayCaptureMap : IEntityTypeConfiguration<DomReplayCapture>
{
    public void Configure(EntityTypeBuilder<DomReplayCapture> builder)
    {
        builder.ToTable("DomReplayCaptures");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ExtractionCaptureId)
               .IsRequired();

        // Full page capture
        builder.Property(x => x.FullHtmlBase64)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ComputedStylesBase64)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ViewportWidth)
               .IsRequired();

        builder.Property(x => x.ViewportHeight)
               .IsRequired();

        builder.Property(x => x.ScrollPositionJson)
               .HasMaxLength(100);

        // Screenshots
        builder.Property(x => x.ScreenshotBase64)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ThumbnailBase64)
               .HasColumnType("nvarchar(max)");

        // Compression info
        builder.Property(x => x.CompressionType)
               .HasMaxLength(20)
               .HasDefaultValue("gzip");

        builder.Property(x => x.OriginalSize)
               .IsRequired();

        builder.Property(x => x.CompressedSize)
               .IsRequired();

        // Metadata
        builder.Property(x => x.PageTitle)
               .HasMaxLength(500);

        builder.Property(x => x.UserAgent)
               .HasMaxLength(500);

        builder.Property(x => x.CapturedAt)
               .IsRequired();

        // Indexes
        builder.HasIndex(x => x.ExtractionCaptureId)
               .HasDatabaseName("IX_DomReplayCaptures_ExtractionCaptureId")
               .IsUnique();

        builder.HasIndex(x => x.CapturedAt)
               .HasDatabaseName("IX_DomReplayCaptures_CapturedAt");

        // One-to-many relationship with extracted elements
        builder.HasMany(x => x.ExtractedElements)
               .WithOne(x => x.DomReplayCapture)
               .HasForeignKey(x => x.DomReplayCaptureId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
