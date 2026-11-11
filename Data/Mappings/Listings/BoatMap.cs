using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class BoatMap : IEntityTypeConfiguration<Boat>
{
    public void Configure(EntityTypeBuilder<Boat> builder)
    {
        // Table configuration
        builder.ToTable("Boats");

        // Primary key
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(b => b.Make)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(b => b.Model)
            .IsRequired()
            .HasMaxLength(100);

        // Optional string properties with lengths
        builder.Property(b => b.Title).HasMaxLength(200);
        builder.Property(b => b.Engine).HasMaxLength(100);
        builder.Property(b => b.HullType).HasMaxLength(50);
        builder.Property(b => b.HullMaterial).HasMaxLength(200);
        builder.Property(b => b.HullConfiguration).HasMaxLength(50);
        builder.Property(b => b.KeelType).HasMaxLength(50);
        builder.Property(b => b.KeelOptions).HasMaxLength(100);
        builder.Property(b => b.HullTypeDetailed).HasMaxLength(100);
        builder.Property(b => b.ConstructionMethod).HasMaxLength(50);
        builder.Property(b => b.BallastType).HasMaxLength(50);
        builder.Property(b => b.RigType).HasMaxLength(50);
        builder.Property(b => b.RiggingTypeDetailed).HasMaxLength(50);
        builder.Property(b => b.EngineStandard).HasMaxLength(50);
        builder.Property(b => b.EngineMakeModel).HasMaxLength(100);
        builder.Property(b => b.EngineFuelType).HasMaxLength(50);
        builder.Property(b => b.EngineOptions).HasMaxLength(200);
        builder.Property(b => b.InteriorLayout).HasMaxLength(100);
        builder.Property(b => b.GalleyType).HasMaxLength(100);
        builder.Property(b => b.Designer).HasMaxLength(100);
        builder.Property(b => b.Builder).HasMaxLength(100);
        builder.Property(b => b.BuildQuality).HasMaxLength(50);
        builder.Property(b => b.BuilderHistory).HasMaxLength(200);
        builder.Property(b => b.DesignerFull).HasMaxLength(200);
        builder.Property(b => b.ClassApprovals).HasMaxLength(500);
        builder.Property(b => b.LastKnownBuilder).HasMaxLength(100);
        builder.Property(b => b.SailboatDataUrl).HasMaxLength(200);
        builder.Property(b => b.WikipediaUrl).HasMaxLength(200);
        builder.Property(b => b.OfficialWebsite).HasMaxLength(500);
        builder.Property(b => b.AssociationLinks).HasMaxLength(500);
        builder.Property(b => b.HistoricalNotes).HasMaxLength(4000);
        builder.Property(b => b.CECategory).HasMaxLength(50);
        builder.Property(b => b.Category).HasMaxLength(100);
        builder.Property(b => b.BoatType).HasMaxLength(100);
        builder.Property(b => b.IntendedUse).HasMaxLength(100);
        builder.Property(b => b.DataSources).HasMaxLength(500);
        builder.Property(b => b.Notes).HasMaxLength(500);
        builder.Property(b => b.EnrichmentSource).HasMaxLength(100);

        // Decimal properties with precision
        builder.Property(b => b.LengthOverall).HasPrecision(8, 2);
        builder.Property(b => b.LengthWaterline).HasPrecision(8, 2);
        builder.Property(b => b.Beam).HasPrecision(8, 2);
        builder.Property(b => b.Draft).HasPrecision(8, 2);
        builder.Property(b => b.DraftMinimum).HasPrecision(8, 2);
        builder.Property(b => b.DraftMaximum).HasPrecision(8, 2);
        builder.Property(b => b.Displacement).HasPrecision(12, 2);
        builder.Property(b => b.Ballast).HasPrecision(12, 2);
        builder.Property(b => b.BallastRatio).HasPrecision(5, 3);
        builder.Property(b => b.SailAreaMain).HasPrecision(8, 2);
        builder.Property(b => b.SailAreaJib).HasPrecision(8, 2);
        builder.Property(b => b.SailAreaTotal).HasPrecision(8, 2);
        builder.Property(b => b.SailAreaReported).HasPrecision(8, 2);
        builder.Property(b => b.SailAreaSpinnaker).HasPrecision(8, 2);
        builder.Property(b => b.SailAreaDisplacementRatio).HasPrecision(5, 3);
        builder.Property(b => b.SailArea).HasPrecision(8, 2);
        builder.Property(b => b.MastHeight).HasPrecision(5, 2);
        builder.Property(b => b.FuelCapacity).HasPrecision(8, 2);
        builder.Property(b => b.WaterCapacity).HasPrecision(8, 2);
        builder.Property(b => b.HoldingCapacity).HasPrecision(8, 2);
        builder.Property(b => b.HoldingTankCapacity).HasPrecision(8, 2);
        builder.Property(b => b.MaxSpeed).HasPrecision(5, 2);
        builder.Property(b => b.CruisingSpeed).HasPrecision(5, 2);
        builder.Property(b => b.MotorRange).HasPrecision(8, 2);
        builder.Property(b => b.HullSpeed).HasPrecision(5, 2);
        builder.Property(b => b.ComfortRatio).HasPrecision(5, 2);
        builder.Property(b => b.CapsizeScreeningFormula).HasPrecision(5, 2);
        builder.Property(b => b.BalanceDisplacementRatio).HasPrecision(5, 2);
        builder.Property(b => b.DisplacementLengthRatio).HasPrecision(5, 2);
        builder.Property(b => b.PoundsPerInchImmersion).HasPrecision(8, 2);
        builder.Property(b => b.OriginalPrice).HasPrecision(14, 2);
        builder.Property(b => b.CurrentMarketValueLow).HasPrecision(14, 2);
        builder.Property(b => b.CurrentMarketValueHigh).HasPrecision(14, 2);
        builder.Property(b => b.DataQualityScore).HasPrecision(3, 2).HasDefaultValue(0.5m);
        builder.Property(b => b.PHRFRating).HasPrecision(5, 2);
        builder.Property(b => b.EnrichmentQualityScore).HasPrecision(5, 2);
        builder.Property(b => b.SailAreaFore).HasPrecision(8, 2);
        builder.Property(b => b.IMeasurement).HasPrecision(8, 2);
        builder.Property(b => b.JMeasurement).HasPrecision(8, 2);
        builder.Property(b => b.PMeasurement).HasPrecision(8, 2);
        builder.Property(b => b.EMeasurement).HasPrecision(8, 2);
        builder.Property(b => b.Headroom).HasPrecision(5, 2);
        builder.Property(b => b.StiffnessNumber).HasPrecision(8, 2);

        // Default values
        builder.Property(b => b.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(b => b.LastUpdatedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(b => b.LastEnrichedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(b => b.IsActive).HasDefaultValue(true);

        // Ignore computed properties
        builder.Ignore(b => b.FullName);
        builder.Ignore(b => b.ProductionYears);
        builder.Ignore(b => b.DisplacementToLengthRatio);
        builder.Ignore(b => b.PricePerFoot);

        // Relationships
        builder.HasMany(b => b.Listings)
            .WithOne(bl => bl.Boat)
            .HasForeignKey(bl => bl.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Images)
            .WithOne(bi => bi.Boat)
            .HasForeignKey(bi => bi.BoatId)
            .OnDelete(DeleteBehavior.Cascade);

        // User submission relationships
        // Using NoAction to avoid cascade path conflicts with other User relationships
        builder.HasOne(b => b.SubmittedByUser)
            .WithMany(u => u.SubmittedBoatModels)
            .HasForeignKey(b => b.SubmittedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(b => b.ApprovedByUser)
            .WithMany()
            .HasForeignKey(b => b.ApprovedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // User submission properties
        builder.Property(b => b.SubmissionStatus).HasMaxLength(20).HasDefaultValue("Approved");
        builder.Property(b => b.IsUserSubmitted).HasDefaultValue(false);

        // Indexes for performance
        builder.HasIndex(b => new { b.Make, b.Model })
            .HasDatabaseName("IX_Boats_Make_Model")
            .IsUnique();

        builder.HasIndex(b => b.Make)
            .HasDatabaseName("IX_Boats_Make");

        builder.HasIndex(b => b.Model)
            .HasDatabaseName("IX_Boats_Model");

        builder.HasIndex(b => b.LengthOverall)
            .HasDatabaseName("IX_Boats_LengthOverall");

        builder.HasIndex(b => b.IsActive)
            .HasDatabaseName("IX_Boats_IsActive");

        builder.HasIndex(b => b.CreatedDate)
            .HasDatabaseName("IX_Boats_CreatedDate");

        builder.HasIndex(b => b.LastEnrichedDate)
            .HasDatabaseName("IX_Boats_LastEnrichedDate");

        builder.HasIndex(b => b.DataQualityScore)
            .HasDatabaseName("IX_Boats_DataQualityScore");

        // User submission indexes
        builder.HasIndex(b => b.SubmittedByUserId)
            .HasDatabaseName("IX_Boats_SubmittedByUserId");

        builder.HasIndex(b => b.IsUserSubmitted)
            .HasDatabaseName("IX_Boats_IsUserSubmitted");

        builder.HasIndex(b => b.SubmissionStatus)
            .HasDatabaseName("IX_Boats_SubmissionStatus");

        // SourceMatch relationship for system-discovered boats
        builder.HasOne(b => b.SourceMatch)
            .WithMany()
            .HasForeignKey(b => b.SourceMatchId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(b => b.SourceMatchId)
            .HasDatabaseName("IX_Boats_SourceMatchId");
    }
}
