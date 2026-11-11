using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.ModelLab;

namespace SailNexus.Data.Mappings.ModelLab;

public class ModelComparisonRunMap : IEntityTypeConfiguration<ModelComparisonRun>
{
    public void Configure(EntityTypeBuilder<ModelComparisonRun> builder)
    {
        builder.ToTable("ModelComparisonRuns");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.RunGuid).IsRequired().HasMaxLength(36);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.CreatedByUserId).HasMaxLength(450);

        builder.Property(x => x.SourceType).IsRequired().HasMaxLength(20);
        builder.Property(x => x.FixtureKey).HasMaxLength(200);
        builder.Property(x => x.TemplateKey).IsRequired().HasMaxLength(64);
        builder.Property(x => x.SourceHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.SourceUrl).HasMaxLength(1000);

        builder.Property(x => x.GroundTruthJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.WarningsJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.WinnersJson).HasColumnType("nvarchar(max)");

        // Status persisted as int; enum values are stable (see ModelComparisonRunStatus).
        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<int>()
               .HasDefaultValue(ModelComparisonRunStatus.Running);
        builder.Property(x => x.Notes).HasMaxLength(2000);

        builder.HasIndex(x => x.RunGuid)
               .IsUnique()
               .HasDatabaseName("IX_ModelComparisonRuns_RunGuid");
        builder.HasIndex(x => x.CreatedAt)
               .IsDescending()
               .HasDatabaseName("IX_ModelComparisonRuns_CreatedAt");
        builder.HasIndex(x => new { x.SourceType, x.DomReplayCaptureId })
               .HasDatabaseName("IX_ModelComparisonRuns_Source");
        builder.HasIndex(x => x.BatchId)
               .HasDatabaseName("IX_ModelComparisonRuns_BatchId");

        // Capture FK: runs survive capture deletion, so SetNull.
        builder.HasOne(x => x.DomReplayCapture)
               .WithMany()
               .HasForeignKey(x => x.DomReplayCaptureId)
               .OnDelete(DeleteBehavior.SetNull);

        // Children: cascade — wiping a run wipes its results.
        builder.HasMany(x => x.Results)
               .WithOne(x => x.Run)
               .HasForeignKey(x => x.RunId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
