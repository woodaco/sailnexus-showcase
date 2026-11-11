using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class ListingImageMap : IEntityTypeConfiguration<ListingImage>
{
    public void Configure(EntityTypeBuilder<ListingImage> builder)
    {
        // Table configuration
        builder.ToTable("ListingImages");

        // Primary key
        builder.HasKey(li => li.Id);
        builder.Property(li => li.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(li => li.BoatListingId)
            .IsRequired();

        builder.Property(li => li.Url)
            .IsRequired()
            .HasMaxLength(500);

        // Content-addressable storage fields
        builder.Property(li => li.ContentHash)
            .HasMaxLength(64);

        builder.Property(li => li.StoragePath)
            .HasMaxLength(200);

        builder.Property(li => li.MimeType)
            .HasMaxLength(50);

        builder.Property(li => li.IsStored)
            .HasDefaultValue(false);

        builder.Property(li => li.StorageError)
            .HasMaxLength(500);

        // Focal point fields
        builder.Property(li => li.FocalPointX).HasColumnType("real");
        builder.Property(li => li.FocalPointY).HasColumnType("real");

        builder.Property(li => li.AltText).HasMaxLength(200);
        builder.Property(li => li.ImageType).HasMaxLength(50);
        builder.Property(li => li.FileFormat).HasMaxLength(10);

        // Default values
        builder.Property(li => li.DisplayOrder).HasDefaultValue(0);
        builder.Property(li => li.IsPrimary).HasDefaultValue(false);
        builder.Property(li => li.IsActive).HasDefaultValue(true);
        builder.Property(li => li.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(li => li.BoatListing)
            .WithMany(bl => bl.Images)
            .HasForeignKey(li => li.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(li => li.BoatListingId)
            .HasDatabaseName("IX_ListingImages_BoatListingId");

        builder.HasIndex(li => new { li.BoatListingId, li.DisplayOrder })
            .HasDatabaseName("IX_ListingImages_BoatListingId_DisplayOrder");

        builder.HasIndex(li => new { li.BoatListingId, li.IsPrimary })
            .HasDatabaseName("IX_ListingImages_BoatListingId_IsPrimary")
            .HasFilter("[IsPrimary] = 1");

        builder.HasIndex(li => li.IsActive)
            .HasDatabaseName("IX_ListingImages_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(li => li.ImageType)
            .HasDatabaseName("IX_ListingImages_ImageType");

        builder.HasIndex(li => li.CreatedDate)
            .HasDatabaseName("IX_ListingImages_CreatedDate");

        // Content hash index for deduplication lookups
        builder.HasIndex(li => li.ContentHash)
            .HasDatabaseName("IX_ListingImages_ContentHash");

        // Index for finding unprocessed images
        builder.HasIndex(li => li.IsStored)
            .HasDatabaseName("IX_ListingImages_IsStored")
            .HasFilter("[IsStored] = 0");

        // Unique index to ensure only one primary image per listing
        builder.HasIndex(li => new { li.BoatListingId, li.IsPrimary })
            .HasDatabaseName("IX_ListingImages_BoatListingId_PrimaryUnique")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");
    }
}
