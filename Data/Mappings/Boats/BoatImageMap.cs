using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Boats;

namespace SailNexus.Data.Mappings.Boats;

public class BoatImageMap : IEntityTypeConfiguration<BoatImage>
{
    public void Configure(EntityTypeBuilder<BoatImage> builder)
    {
        // Table configuration
        builder.ToTable("BoatImages");

        // Primary key
        builder.HasKey(bi => bi.Id);
        builder.Property(bi => bi.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(bi => bi.BoatId)
            .IsRequired();

        builder.Property(bi => bi.Url)
            .IsRequired()
            .HasMaxLength(500);

        // Optional string properties with lengths
        builder.Property(bi => bi.LocalPath).HasMaxLength(500);
        builder.Property(bi => bi.ContentHash).HasMaxLength(64);
        builder.Property(bi => bi.StoragePath).HasMaxLength(200);
        builder.Property(bi => bi.IsStored).HasDefaultValue(false);
        builder.Property(bi => bi.StorageError).HasMaxLength(500);
        builder.Property(bi => bi.MimeType).HasMaxLength(50);
        builder.Property(bi => bi.AltText).HasMaxLength(200);
        builder.Property(bi => bi.ImageType).HasMaxLength(50);
        builder.Property(bi => bi.FileFormat).HasMaxLength(10);

        // AI Analysis fields
        builder.Property(bi => bi.AiGeneratedAltText).HasMaxLength(500);
        builder.Property(bi => bi.AnalysisConfidence).HasColumnType("real");
        builder.Property(bi => bi.IsAnalyzed).HasDefaultValue(false);
        builder.Property(bi => bi.FocalPointX).HasColumnType("real");
        builder.Property(bi => bi.FocalPointY).HasColumnType("real");

        // Default values
        builder.Property(bi => bi.DisplayOrder).HasDefaultValue(0);
        builder.Property(bi => bi.IsPrimary).HasDefaultValue(false);
        builder.Property(bi => bi.IsActive).HasDefaultValue(true);
        builder.Property(bi => bi.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(bi => bi.Boat)
            .WithMany(b => b.Images)
            .HasForeignKey(bi => bi.BoatId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(bi => bi.BoatId)
            .HasDatabaseName("IX_BoatImages_BoatId");

        builder.HasIndex(bi => new { bi.BoatId, bi.DisplayOrder })
            .HasDatabaseName("IX_BoatImages_BoatId_DisplayOrder");

        builder.HasIndex(bi => new { bi.BoatId, bi.IsPrimary })
            .HasDatabaseName("IX_BoatImages_BoatId_IsPrimary")
            .HasFilter("[IsPrimary] = 1");

        builder.HasIndex(bi => bi.IsActive)
            .HasDatabaseName("IX_BoatImages_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(bi => bi.ImageType)
            .HasDatabaseName("IX_BoatImages_ImageType");

        builder.HasIndex(bi => bi.CreatedDate)
            .HasDatabaseName("IX_BoatImages_CreatedDate");

        // Content-hash index for lookups
        builder.HasIndex(bi => bi.ContentHash)
            .HasDatabaseName("IX_BoatImages_ContentHash");

        // Index for finding unprocessed images
        builder.HasIndex(bi => bi.IsStored)
            .HasDatabaseName("IX_BoatImages_IsStored")
            .HasFilter("[IsStored] = 0");

        // Index for finding unanalyzed images
        builder.HasIndex(bi => bi.IsAnalyzed)
            .HasDatabaseName("IX_BoatImages_IsAnalyzed")
            .HasFilter("[IsAnalyzed] = 0");

        // Unique index to ensure only one primary image per boat
        builder.HasIndex(bi => new { bi.BoatId, bi.IsPrimary })
            .HasDatabaseName("IX_BoatImages_BoatId_PrimaryUnique")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");
    }
}
