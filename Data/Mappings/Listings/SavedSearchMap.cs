using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class SavedSearchMap : IEntityTypeConfiguration<SavedSearch>
{
    public void Configure(EntityTypeBuilder<SavedSearch> builder)
    {
        // Table configuration
        builder.ToTable("SavedSearches");

        // Primary key
        builder.HasKey(ss => ss.Id);
        builder.Property(ss => ss.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(ss => ss.UserId)
            .IsRequired()
            .HasColumnType("int"); // References User.Id in main database context

        builder.Property(ss => ss.Name)
            .IsRequired()
            .HasMaxLength(100);

        // Search type (listings or models)
        builder.Property(ss => ss.SearchType)
            .HasMaxLength(20)
            .HasDefaultValue("listings");

        // Optional string properties with lengths
        builder.Property(ss => ss.Make).HasMaxLength(100);
        builder.Property(ss => ss.Model).HasMaxLength(100);
        builder.Property(ss => ss.Location).HasMaxLength(100);
        builder.Property(ss => ss.HullMaterial).HasMaxLength(50);
        builder.Property(ss => ss.HullConfiguration).HasMaxLength(50);
        builder.Property(ss => ss.EngineType).HasMaxLength(50);
        builder.Property(ss => ss.Keywords).HasMaxLength(100);
        builder.Property(ss => ss.Sources).HasMaxLength(500);
        builder.Property(ss => ss.SearchCriteria).HasColumnType("nvarchar(max)");

        // Decimal properties with precision
        builder.Property(ss => ss.MinPrice).HasPrecision(18, 2);
        builder.Property(ss => ss.MaxPrice).HasPrecision(18, 2);
        builder.Property(ss => ss.MinLength).HasPrecision(8, 2);
        builder.Property(ss => ss.MaxLength).HasPrecision(8, 2);
        builder.Property(ss => ss.MinBeam).HasPrecision(8, 2);
        builder.Property(ss => ss.MaxBeam).HasPrecision(8, 2);
        builder.Property(ss => ss.MinDraft).HasPrecision(8, 2);
        builder.Property(ss => ss.MaxDraft).HasPrecision(8, 2);
        builder.Property(ss => ss.MinBluewaterRating).HasPrecision(3, 1); // 0-10 rating scale

        // Default values
        builder.Property(ss => ss.OnlyBluewaterCapable).HasDefaultValue(false);
        builder.Property(ss => ss.EnableAlerts).HasDefaultValue(true);
        builder.Property(ss => ss.AlertFrequency).HasDefaultValue(24);
        builder.Property(ss => ss.ResultCount).HasDefaultValue(0);
        builder.Property(ss => ss.IsActive).HasDefaultValue(true);
        builder.Property(ss => ss.NotificationEnabled).HasDefaultValue(true);
        builder.Property(ss => ss.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(ss => ss.User)
            .WithMany(u => u.SavedSearches)
            .HasForeignKey(ss => ss.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(ss => ss.UserId)
            .HasDatabaseName("IX_SavedSearches_UserId");

        builder.HasIndex(ss => new { ss.UserId, ss.Name })
            .HasDatabaseName("IX_SavedSearches_UserId_Name")
            .IsUnique();

        builder.HasIndex(ss => ss.IsActive)
            .HasDatabaseName("IX_SavedSearches_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(ss => ss.EnableAlerts)
            .HasDatabaseName("IX_SavedSearches_EnableAlerts")
            .HasFilter("[EnableAlerts] = 1");

        builder.HasIndex(ss => ss.CreatedDate)
            .HasDatabaseName("IX_SavedSearches_CreatedDate");

        builder.HasIndex(ss => ss.LastRunDate)
            .HasDatabaseName("IX_SavedSearches_LastRunDate");

        // Composite index for alert processing
        builder.HasIndex(ss => new { ss.EnableAlerts, ss.IsActive, ss.LastRunDate })
            .HasDatabaseName("IX_SavedSearches_Alerts_Processing")
            .HasFilter("[EnableAlerts] = 1 AND [IsActive] = 1");
    }
}
