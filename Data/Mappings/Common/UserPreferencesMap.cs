using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Common;

namespace SailNexus.Data.Mappings.Common;

public class UserPreferencesMap : IEntityTypeConfiguration<UserPreferences>
{
    public void Configure(EntityTypeBuilder<UserPreferences> builder)
    {
        // Table configuration
        builder.ToTable("UserPreferences");

        // Primary key
        builder.HasKey(up => up.Id);
        builder.Property(up => up.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(up => up.UserId)
            .IsRequired()
            .HasColumnType("int"); // References User.Id in main database context

        builder.Property(up => up.IntendedUse)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue("");

        // String properties with specific lengths
        builder.Property(up => up.PreferredCurrency).HasMaxLength(10).HasDefaultValue("USD");
        builder.Property(up => up.PreferredLanguage).HasMaxLength(10).HasDefaultValue("en");
        builder.Property(up => up.TimeZone).HasMaxLength(100).HasDefaultValue("UTC");
        builder.Property(up => up.Theme).HasMaxLength(20).HasDefaultValue("light");
        builder.Property(up => up.PreferredPriceRange).HasMaxLength(50);
        builder.Property(up => up.PreferredLengthRange).HasMaxLength(50);
        builder.Property(up => up.PreferredYearRange).HasMaxLength(50);

        // JSON properties
        builder.Property(up => up.PreferredMakesJson).HasColumnType("nvarchar(max)");
        builder.Property(up => up.PreferredLocationsJson).HasColumnType("nvarchar(max)");
        builder.Property(up => up.RequiredFeaturesJson).HasColumnType("nvarchar(max)");
        builder.Property(up => up.AvoidFeaturesJson).HasColumnType("nvarchar(max)");
        builder.Property(up => up.PreferredBoatTypesJson).HasColumnType("nvarchar(max)");
        builder.Property(up => up.FeatureWeightsJson).HasColumnType("nvarchar(max)");

        // Decimal properties with precision
        builder.Property(up => up.PreferredMinPrice).HasPrecision(18, 2);
        builder.Property(up => up.PreferredMaxPrice).HasPrecision(18, 2);
        builder.Property(up => up.MinPrice).HasPrecision(18, 2);
        builder.Property(up => up.MaxPrice).HasPrecision(18, 2);
        builder.Property(up => up.MinLength).HasPrecision(8, 2);
        builder.Property(up => up.MaxLength).HasPrecision(8, 2);
        builder.Property(up => up.MaxBudget).HasPrecision(18, 2);
        builder.Property(up => up.RiskTolerance).HasPrecision(3, 1);
        builder.Property(up => up.MaxTravelDistance).HasPrecision(8, 2);
        builder.Property(up => up.DefaultSearchRadius).HasPrecision(8, 2).HasDefaultValue(100);

        // Default values for boolean properties
        builder.Property(up => up.PrefersNewBoats).HasDefaultValue(false);
        builder.Property(up => up.PrefersProjectBoats).HasDefaultValue(false);
        builder.Property(up => up.BluewaterCruising).HasDefaultValue(false);
        builder.Property(up => up.EmailNotifications).HasDefaultValue(true);
        builder.Property(up => up.SmsNotifications).HasDefaultValue(false);
        builder.Property(up => up.PushNotifications).HasDefaultValue(true);
        builder.Property(up => up.AutoSaveSearches).HasDefaultValue(true);
        builder.Property(up => up.ShowAdvancedFilters).HasDefaultValue(false);

        // Date properties
        builder.Property(up => up.LastUpdated)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(up => up.User)
            .WithOne(u => u.UserPreferences)
            .HasForeignKey<UserPreferences>(up => up.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Ignore computed properties
        builder.Ignore(up => up.PreferredMakes);
        builder.Ignore(up => up.PreferredLocations);
        builder.Ignore(up => up.RequiredFeatures);
        builder.Ignore(up => up.AvoidFeatures);
        builder.Ignore(up => up.PreferredBoatTypes);
        builder.Ignore(up => up.FeatureWeights);

        // Indexes for performance
        builder.HasIndex(up => up.UserId)
            .HasDatabaseName("IX_UserPreferences_UserId")
            .IsUnique();

        builder.HasIndex(up => up.LastUpdated)
            .HasDatabaseName("IX_UserPreferences_LastUpdated");

        builder.HasIndex(up => up.IntendedUse)
            .HasDatabaseName("IX_UserPreferences_IntendedUse");

        builder.HasIndex(up => up.ExperienceLevel)
            .HasDatabaseName("IX_UserPreferences_ExperienceLevel");

        builder.HasIndex(up => up.BluewaterCruising)
            .HasDatabaseName("IX_UserPreferences_BluewaterCruising")
            .HasFilter("[BluewaterCruising] = 1");

        // Composite indexes for common queries
        builder.HasIndex(up => new { up.PreferredMinPrice, up.PreferredMaxPrice })
            .HasDatabaseName("IX_UserPreferences_PriceRange");

        builder.HasIndex(up => new { up.PreferredMinLength, up.PreferredMaxLength })
            .HasDatabaseName("IX_UserPreferences_LengthRange");
    }
}
