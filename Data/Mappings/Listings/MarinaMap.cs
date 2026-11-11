using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class MarinaMap : IEntityTypeConfiguration<Marina>
{
    public void Configure(EntityTypeBuilder<Marina> builder)
    {
        // Table configuration
        builder.ToTable("Marinas");

        // Primary key
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(m => m.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(m => m.Latitude)
            .IsRequired()
            .HasPrecision(10, 8);

        builder.Property(m => m.Longitude)
            .IsRequired()
            .HasPrecision(11, 8);

        // Optional string properties with lengths
        builder.Property(m => m.Address).HasMaxLength(500);
        builder.Property(m => m.City).HasMaxLength(100);
        builder.Property(m => m.State).HasMaxLength(50);
        builder.Property(m => m.PostalCode).HasMaxLength(20);
        builder.Property(m => m.Country).HasMaxLength(100).HasDefaultValue("United States");
        builder.Property(m => m.Phone).HasMaxLength(20);
        builder.Property(m => m.Website).HasMaxLength(255);
        builder.Property(m => m.Email).HasMaxLength(255);
        builder.Property(m => m.Description).HasMaxLength(1000);
        builder.Property(m => m.Amenities).HasMaxLength(500);

        // Decimal properties with precision
        builder.Property(m => m.MaxBeam).HasPrecision(8, 2);
        builder.Property(m => m.MaxLength).HasPrecision(8, 2);
        builder.Property(m => m.MaxDraft).HasPrecision(8, 2);
        builder.Property(m => m.DockageRate).HasPrecision(5, 2);

        // Default values
        builder.Property(m => m.IsActive).HasDefaultValue(true);
        builder.Property(m => m.HasFuel).HasDefaultValue(false);
        builder.Property(m => m.HasPumpOut).HasDefaultValue(false);
        builder.Property(m => m.HasElectricity).HasDefaultValue(false);
        builder.Property(m => m.HasWater).HasDefaultValue(false);
        builder.Property(m => m.HasWifi).HasDefaultValue(false);
        builder.Property(m => m.HasShower).HasDefaultValue(false);
        builder.Property(m => m.HasLaundry).HasDefaultValue(false);
        builder.Property(m => m.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(m => m.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed properties
        builder.Ignore(m => m.FormattedLocation);
        builder.Ignore(m => m.AmenitiesList);

        // Foreign key relationships
        builder.HasOne(m => m.GeographicRegion)
            .WithMany(gr => gr.Marinas)
            .HasForeignKey(m => m.GeographicRegionId)
            .OnDelete(DeleteBehavior.SetNull);

        // Collection relationships
        builder.HasMany(m => m.Listings)
            .WithOne(bl => bl.Marina)
            .HasForeignKey(bl => bl.MarinaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(m => m.Name)
            .HasDatabaseName("IX_Marinas_Name");

        builder.HasIndex(m => new { m.City, m.State })
            .HasDatabaseName("IX_Marinas_City_State");

        builder.HasIndex(m => m.IsActive)
            .HasDatabaseName("IX_Marinas_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(m => m.GeographicRegionId)
            .HasDatabaseName("IX_Marinas_GeographicRegionId");

        // Composite index for location searches
        builder.HasIndex(m => new { m.Latitude, m.Longitude })
            .HasDatabaseName("IX_Marinas_Location");

        // Index for amenity searches
        builder.HasIndex(m => new { m.HasFuel, m.HasPumpOut, m.HasElectricity })
            .HasDatabaseName("IX_Marinas_BasicAmenities");
    }
}
