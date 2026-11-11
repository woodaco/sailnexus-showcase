using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class BlueWaterRatingMap : IEntityTypeConfiguration<BlueWaterRating>
{
    public void Configure(EntityTypeBuilder<BlueWaterRating> builder)
    {
        // Table configuration
        builder.ToTable("BlueWaterRatings");

        // Primary key
        builder.HasKey(bwr => bwr.Id);
        builder.Property(bwr => bwr.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(bwr => bwr.BoatListingId)
            .IsRequired();

        builder.Property(bwr => bwr.SeaworthinessScore)
            .IsRequired();

        builder.Property(bwr => bwr.SelfSufficiencyScore)
            .IsRequired();

        builder.Property(bwr => bwr.HandlingScore)
            .IsRequired();

        builder.Property(bwr => bwr.SafetyScore)
            .IsRequired();

        builder.Property(bwr => bwr.ComfortScore)
            .IsRequired();

        builder.Property(bwr => bwr.ReliabilityScore)
            .IsRequired();

        builder.Property(bwr => bwr.OverallScore)
            .IsRequired()
            .HasPrecision(3, 1);

        // Date properties
        builder.Property(bwr => bwr.RatingDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(bwr => bwr.LastUpdatedDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // String properties
        builder.Property(bwr => bwr.RatedBy)
            .HasMaxLength(50);

        // Text properties
        builder.Property(bwr => bwr.AnalysisNotes)
            .HasColumnType("nvarchar(max)");

        builder.Property(bwr => bwr.RecommendedUpgrades)
            .HasColumnType("nvarchar(max)");

        builder.Property(bwr => bwr.PotentialConcerns)
            .HasColumnType("nvarchar(max)");

        builder.Property(bwr => bwr.UpgradeRecommendations)
            .HasColumnType("nvarchar(max)");

        // Boolean properties with default values
        builder.Property(bwr => bwr.HasProtectedCockpit).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasStormSails).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasWatermaker).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasSSBRadio).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasSolarPanels).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasWindVane).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasLiferaft).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasEPIRB).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasRadar).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasGPS).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasAutopilot).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasChartplotter).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasVHFRadio).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasAIS).HasDefaultValue(false);
        builder.Property(bwr => bwr.MeetsMinimumWaterCapacity).HasDefaultValue(false);
        builder.Property(bwr => bwr.MeetsMinimumFuelCapacity).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasAdequateStorage).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasSolidGlassHull).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasReinforcedBow).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasSkegRudder).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasReefableMainsail).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasStaysail).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasFurlingJib).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasReliableDieselEngine).HasDefaultValue(false);
        builder.Property(bwr => bwr.HasSparePartsKit).HasDefaultValue(false);

        // Foreign key relationships
        builder.HasOne(bwr => bwr.BoatListing)
            .WithOne(bl => bl.BlueWaterRating)
            .HasForeignKey<BlueWaterRating>(bwr => bwr.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(bwr => bwr.BoatListingId)
            .HasDatabaseName("IX_BlueWaterRatings_BoatListingId")
            .IsUnique();

        builder.HasIndex(bwr => bwr.OverallScore)
            .HasDatabaseName("IX_BlueWaterRatings_OverallScore");

        builder.HasIndex(bwr => bwr.RatingDate)
            .HasDatabaseName("IX_BlueWaterRatings_RatingDate");

        builder.HasIndex(bwr => bwr.RatedBy)
            .HasDatabaseName("IX_BlueWaterRatings_RatedBy");

        // Composite indexes for common queries
        builder.HasIndex(bwr => new { bwr.OverallScore, bwr.RatingDate })
            .HasDatabaseName("IX_BlueWaterRatings_OverallScore_RatingDate");

        // Check constraints for scores (0-10 scale)
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_SeaworthinessScore", "[SeaworthinessScore] >= 0 AND [SeaworthinessScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_SelfSufficiencyScore", "[SelfSufficiencyScore] >= 0 AND [SelfSufficiencyScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_HandlingScore", "[HandlingScore] >= 0 AND [HandlingScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_SafetyScore", "[SafetyScore] >= 0 AND [SafetyScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_ComfortScore", "[ComfortScore] >= 0 AND [ComfortScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_ReliabilityScore", "[ReliabilityScore] >= 0 AND [ReliabilityScore] <= 10"));
        builder.ToTable(t => t.HasCheckConstraint("CK_BlueWaterRatings_OverallScore", "[OverallScore] >= 0.0 AND [OverallScore] <= 10.0"));
    }
}
