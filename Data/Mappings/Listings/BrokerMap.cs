using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class BrokerMap : IEntityTypeConfiguration<Broker>
{
    public void Configure(EntityTypeBuilder<Broker> builder)
    {
        // Table configuration
        builder.ToTable("Brokers");

        // Primary key
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(b => b.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(b => b.Company)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(b => b.Phone)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(b => b.Email)
            .IsRequired()
            .HasMaxLength(255);

        // Optional string properties with lengths
        builder.Property(b => b.LicenseNumber).HasMaxLength(50);
        builder.Property(b => b.Website).HasMaxLength(500);
        builder.Property(b => b.Biography).HasMaxLength(2000);
        builder.Property(b => b.Languages).HasMaxLength(200);
        builder.Property(b => b.Specialties).HasMaxLength(500);
        builder.Property(b => b.Address).HasMaxLength(500);
        builder.Property(b => b.City).HasMaxLength(100);
        builder.Property(b => b.State).HasMaxLength(50);
        builder.Property(b => b.PostalCode).HasMaxLength(20);
        builder.Property(b => b.Country).HasMaxLength(100).HasDefaultValue("United States");
        builder.Property(b => b.CreatedBy).HasMaxLength(450);
        builder.Property(b => b.UpdatedBy).HasMaxLength(450);

        // Decimal properties with precision
        builder.Property(b => b.Rating).HasPrecision(3, 2).HasDefaultValue(0);
        builder.Property(b => b.Latitude).HasPrecision(10, 8);
        builder.Property(b => b.Longitude).HasPrecision(11, 8);

        // Default values
        builder.Property(b => b.ReviewCount).HasDefaultValue(0);
        builder.Property(b => b.IsActive).HasDefaultValue(true);
        builder.Property(b => b.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(b => b.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed properties
        builder.Ignore(b => b.DisplayName);
        builder.Ignore(b => b.FormattedAddress);

        // Collection relationships
        builder.HasMany(b => b.Listings)
            .WithOne(bl => bl.Broker)
            .HasForeignKey(bl => bl.BrokerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Reviews)
            .WithOne(br => br.Broker)
            .HasForeignKey(br => br.BrokerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(b => b.Name)
            .HasDatabaseName("IX_Brokers_Name");

        builder.HasIndex(b => b.Company)
            .HasDatabaseName("IX_Brokers_Company");

        builder.HasIndex(b => b.Email)
            .HasDatabaseName("IX_Brokers_Email")
            .IsUnique();

        builder.HasIndex(b => b.Phone)
            .HasDatabaseName("IX_Brokers_Phone");

        builder.HasIndex(b => b.IsActive)
            .HasDatabaseName("IX_Brokers_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(b => b.Rating)
            .HasDatabaseName("IX_Brokers_Rating");

        builder.HasIndex(b => new { b.City, b.State })
            .HasDatabaseName("IX_Brokers_City_State");

        // Composite index for location searches
        builder.HasIndex(b => new { b.Latitude, b.Longitude })
            .HasDatabaseName("IX_Brokers_Location");
    }
}
