#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Enrichment;

namespace SailNexus.Data.Mappings.Enrichment;

public sealed class SailboatDataMatchMap : IEntityTypeConfiguration<SailboatDataMatch>
{
    public void Configure(EntityTypeBuilder<SailboatDataMatch> builder)
    {
        builder.ToTable("SailboatDataMatches");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        // Match identification
        builder.Property(x => x.BoatName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.SailboatDataUrl).IsRequired().HasMaxLength(500);
        builder.Property(x => x.SailboatDataSlug).HasMaxLength(200);

        // Confidence
        builder.Property(x => x.ConfidenceScore).IsRequired().HasPrecision(5, 4);
        builder.Property(x => x.ConfidenceReason).HasMaxLength(500);
        builder.Property(x => x.Rank).IsRequired().HasDefaultValue(0);

        // Key specifications
        builder.Property(x => x.Loa).HasPrecision(10, 2);
        builder.Property(x => x.Lwl).HasPrecision(10, 2);
        builder.Property(x => x.Beam).HasPrecision(10, 2);
        builder.Property(x => x.Draft).HasPrecision(10, 2);
        builder.Property(x => x.Displacement).HasPrecision(12, 2);
        builder.Property(x => x.Ballast).HasPrecision(12, 2);
        builder.Property(x => x.SailArea).HasPrecision(10, 2);

        builder.Property(x => x.HullType).HasMaxLength(100);
        builder.Property(x => x.RigType).HasMaxLength(100);
        builder.Property(x => x.Construction).HasMaxLength(100);
        builder.Property(x => x.Designer).HasMaxLength(200);
        builder.Property(x => x.Builder).HasMaxLength(200);

        // Sail plan dimensions (I, J, P, E)
        builder.Property(x => x.IMeasurement).HasPrecision(10, 2);
        builder.Property(x => x.JMeasurement).HasPrecision(10, 2);
        builder.Property(x => x.PMeasurement).HasPrecision(10, 2);
        builder.Property(x => x.EMeasurement).HasPrecision(10, 2);
        builder.Property(x => x.SailAreaFore).HasPrecision(10, 2);
        builder.Property(x => x.ForestayLength).HasPrecision(10, 2);
        builder.Property(x => x.MastHeight).HasPrecision(10, 2);

        // Performance ratios
        builder.Property(x => x.SailAreaDisplacementRatio).HasPrecision(8, 4);
        builder.Property(x => x.DisplacementLengthRatio).HasPrecision(10, 2);
        builder.Property(x => x.StiffnessNumber).HasPrecision(8, 4);
        builder.Property(x => x.KeelSailPlanRatio).HasPrecision(8, 4);
        builder.Property(x => x.BallastNumber).HasPrecision(8, 4);
        builder.Property(x => x.ComfortRatio).HasPrecision(10, 2);

        // Accommodation
        builder.Property(x => x.Headroom).HasPrecision(6, 2);

        // Engine
        builder.Property(x => x.EngineMake).HasMaxLength(100);
        builder.Property(x => x.EngineType).HasMaxLength(50);

        // Images
        builder.Property(x => x.MainImageUrl).HasMaxLength(500);
        builder.Property(x => x.SailPlanImageUrl).HasMaxLength(500);

        // JSON payloads
        builder.Property(x => x.ExtractedSpecsJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.ImageUrlsJson).HasColumnType("nvarchar(max)");

        // Timestamps
        builder.Property(x => x.CreatedAt).IsRequired();

        // Indexes — parent-job FK is configured on BoatEnrichmentJobMap (HasMany → Matches);
        // do not duplicate the relationship here.
        builder.HasIndex(x => x.BoatEnrichmentJobId)
               .HasDatabaseName("IX_SailboatDataMatches_BoatEnrichmentJobId");

        builder.HasIndex(x => x.ConfidenceScore)
               .HasDatabaseName("IX_SailboatDataMatches_ConfidenceScore");

        builder.HasIndex(x => x.SailboatDataUrl)
               .HasDatabaseName("IX_SailboatDataMatches_SailboatDataUrl");

        // DomCapture relationship (inverse collection is on SailboatDataDomCapture.Matches)
        builder.HasOne(x => x.DomCapture)
               .WithMany(x => x.Matches)
               .HasForeignKey(x => x.DomCaptureId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
