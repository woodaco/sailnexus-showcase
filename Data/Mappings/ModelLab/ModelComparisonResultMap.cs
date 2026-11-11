using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.ModelLab;

namespace SailNexus.Data.Mappings.ModelLab;

public class ModelComparisonResultMap : IEntityTypeConfiguration<ModelComparisonResult>
{
    public void Configure(EntityTypeBuilder<ModelComparisonResult> builder)
    {
        builder.ToTable("ModelComparisonResults");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.ModelId).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Label).HasMaxLength(200);

        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.JsonValidity).HasDefaultValue(true);

        builder.Property(x => x.Error).HasMaxLength(1000);
        builder.Property(x => x.ErrorKind).HasMaxLength(50);

        // Decimal precision — MUST be explicit per CLAUDE.md or EF will
        // default to (18,2) and lose resolution on small cost values.
        // Token counts + cost live on LlmUsageRecord (FK below) — not
        // denormalized onto this row.
        builder.Property(x => x.OverallAccuracyPct).HasPrecision(5, 2);
        builder.Property(x => x.CriticalAccuracyPct).HasPrecision(5, 2);
        builder.Property(x => x.CompletenessPct).HasPrecision(5, 2);
        builder.Property(x => x.WeightedAccuracyPct).HasPrecision(5, 2);
        builder.Property(x => x.QualityScore).HasPrecision(5, 4);

        builder.Property(x => x.ExtractedDataJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.FieldScoresJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.RawLlmResponseJson).HasColumnType("nvarchar(max)");

        builder.HasIndex(x => new { x.RunId, x.Ordinal })
               .HasDatabaseName("IX_ModelComparisonResults_RunId_Ordinal");
        builder.HasIndex(x => new { x.ModelId, x.CompletedAt })
               .HasDatabaseName("IX_ModelComparisonResults_ModelId_CompletedAt");

        // LlmProvider FK: keep result if provider deleted.
        builder.HasOne(x => x.LlmProvider)
               .WithMany()
               .HasForeignKey(x => x.LlmProviderId)
               .OnDelete(DeleteBehavior.SetNull);

        // LlmServer FK: keep result if server deleted.
        builder.HasOne(x => x.LlmServer)
               .WithMany()
               .HasForeignKey(x => x.LlmServerId)
               .OnDelete(DeleteBehavior.SetNull);

        // LlmUsageRecord FK: usage records get purged by retention
        // policies — results survive that.
        builder.HasOne(x => x.LlmUsageRecord)
               .WithMany()
               .HasForeignKey(x => x.LlmUsageRecordId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
