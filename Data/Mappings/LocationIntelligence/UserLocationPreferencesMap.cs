using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LocationIntelligence;

namespace SailNexus.Data.Mappings.LocationIntelligence;

/// <summary>
/// Entity Framework mapping configuration for UserLocationPreferences
/// </summary>
public class UserLocationPreferencesMap : IEntityTypeConfiguration<UserLocationPreferences>
{
    public void Configure(EntityTypeBuilder<UserLocationPreferences> builder)
    {
        builder.ToTable("UserLocationPreferences");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.Id)
            .ValueGeneratedOnAdd();

        // User relationship - required
        builder.Property(u => u.UserId)
            .IsRequired();

        // Geographic Preferences with high precision for coordinates
        builder.Property(u => u.HomeLatitude)
            .HasPrecision(10, 6);

        builder.Property(u => u.HomeLongitude)
            .HasPrecision(10, 6);

        builder.Property(u => u.HomeCity)
            .HasMaxLength(100)
            .IsUnicode();

        builder.Property(u => u.HomeState)
            .HasMaxLength(50)
            .IsUnicode();

        builder.Property(u => u.HomeCountry)
            .HasMaxLength(50)
            .IsUnicode();

        // Travel preferences with defaults
        builder.Property(u => u.MaxTravelDistance)
            .HasPrecision(8, 2)
            .HasDefaultValue(500);

        builder.Property(u => u.TravelBudget)
            .HasPrecision(8, 2)
            .HasDefaultValue(2000);

        // Location type preferences with defaults
        builder.Property(u => u.PreferCoastal)
            .HasDefaultValue(false);

        builder.Property(u => u.PreferFreshwater)
            .HasDefaultValue(false);

        builder.Property(u => u.PreferMajorMarinas)
            .HasDefaultValue(true);

        builder.Property(u => u.AvoidHurricaneZones)
            .HasDefaultValue(false);

        builder.Property(u => u.PreferNearAirports)
            .HasDefaultValue(true);

        // JSON arrays for flexible lists
        builder.Property(u => u.PreferredStates)
            .HasMaxLength(1000)
            .HasDefaultValue("[]");

        builder.Property(u => u.AvoidStates)
            .HasMaxLength(1000)
            .HasDefaultValue("[]");

        builder.Property(u => u.PreferredRegions)
            .HasMaxLength(1000)
            .HasDefaultValue("[]");

        // Revealed preferences from interactions
        builder.Property(u => u.FrequentlyViewedRegions)
            .HasMaxLength(2000)
            .HasDefaultValue("[]");

        builder.Property(u => u.FavoritedRegions)
            .HasMaxLength(2000)
            .HasDefaultValue("[]");

        builder.Property(u => u.AverageViewDistance)
            .HasPrecision(8, 2)
            .HasDefaultValue(0);

        builder.Property(u => u.AverageFavoriteDistance)
            .HasPrecision(8, 2)
            .HasDefaultValue(0);

        // Travel preferences
        builder.Property(u => u.WillingToFly)
            .HasDefaultValue(true);

        builder.Property(u => u.PreferDrivable)
            .HasDefaultValue(true);

        builder.Property(u => u.ConsiderShipping)
            .HasDefaultValue(false);

        builder.Property(u => u.MaxFlightCost)
            .HasPrecision(8, 2)
            .HasDefaultValue(800);

        // Analytics metadata
        builder.Property(u => u.TotalInteractionsAnalyzed)
            .HasDefaultValue(0);

        // Timestamps
        builder.Property(u => u.CreatedDate)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(u => u.UserId)
            .IsUnique()
            .HasDatabaseName("IX_UserLocationPreferences_UserId");

        builder.HasIndex(u => new { u.HomeLatitude, u.HomeLongitude })
            .HasDatabaseName("IX_UserLocationPreferences_HomeCoordinates");

        builder.HasIndex(u => u.LastAnalysisDate)
            .HasDatabaseName("IX_UserLocationPreferences_LastAnalysis");

        // Foreign Key Relationships - Reference User.Id from main database context
        builder.HasOne(u => u.User)
            .WithOne(u => u.UserLocationPreferences)
            .HasForeignKey<UserLocationPreferences>(u => u.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
