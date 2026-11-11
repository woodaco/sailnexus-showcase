using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class GeographicRegionMap : IEntityTypeConfiguration<GeographicRegion>
{
    public void Configure(EntityTypeBuilder<GeographicRegion> builder)
    {
        // Table configuration
        builder.ToTable("GeographicRegions");

        // Primary key
        builder.HasKey(gr => gr.Id);
        builder.Property(gr => gr.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(gr => gr.Name)
            .IsRequired()
            .HasMaxLength(100);

        // Optional string properties with lengths
        builder.Property(gr => gr.RegionType).HasMaxLength(50).HasDefaultValue("General");
        builder.Property(gr => gr.Description).HasMaxLength(1000);
        builder.Property(gr => gr.State).HasMaxLength(100);
        builder.Property(gr => gr.Country).HasMaxLength(100).HasDefaultValue("United States");

        // Decimal properties with precision
        builder.Property(gr => gr.CenterLatitude).HasPrecision(10, 8);
        builder.Property(gr => gr.CenterLongitude).HasPrecision(11, 8);
        builder.Property(gr => gr.NorthBound).HasPrecision(10, 8);
        builder.Property(gr => gr.SouthBound).HasPrecision(10, 8);
        builder.Property(gr => gr.EastBound).HasPrecision(11, 8);
        builder.Property(gr => gr.WestBound).HasPrecision(11, 8);

        // Default values
        builder.Property(gr => gr.IsActive).HasDefaultValue(true);

        // Self-referencing relationship for hierarchy
        builder.HasOne(gr => gr.ParentRegion)
            .WithMany(gr => gr.ChildRegions)
            .HasForeignKey(gr => gr.ParentRegionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Collection relationships
        builder.HasMany(gr => gr.Marinas)
            .WithOne(m => m.GeographicRegion)
            .HasForeignKey(m => m.GeographicRegionId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes for performance
        builder.HasIndex(gr => gr.Name)
            .HasDatabaseName("IX_GeographicRegions_Name");

        builder.HasIndex(gr => gr.RegionType)
            .HasDatabaseName("IX_GeographicRegions_RegionType");

        builder.HasIndex(gr => gr.IsActive)
            .HasDatabaseName("IX_GeographicRegions_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(gr => gr.ParentRegionId)
            .HasDatabaseName("IX_GeographicRegions_ParentRegionId");

        builder.HasIndex(gr => new { gr.State, gr.Country })
            .HasDatabaseName("IX_GeographicRegions_State_Country");

        // Composite index for geographic searches
        builder.HasIndex(gr => new { gr.CenterLatitude, gr.CenterLongitude })
            .HasDatabaseName("IX_GeographicRegions_Center");
    }
}
