using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Testing;

namespace SailNexus.Data.Mappings.Testing;

public class ExperimentResultMap : IEntityTypeConfiguration<ExperimentResult>
{
    public void Configure(EntityTypeBuilder<ExperimentResult> builder)
    {
        builder.ToTable("ExperimentResults");
        builder.HasKey(e => e.Id);

        // Configure string properties
        builder.Property(e => e.EventType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.SessionId)
            .HasMaxLength(100);

        // Configure decimal precision
        builder.Property(e => e.MetricValue)
            .HasPrecision(10, 4);

        // Configure datetime defaults
        builder.Property(e => e.RecordedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships
        builder.HasOne(e => e.Variant)
            .WithMany(v => v.Results)
            .HasForeignKey(e => e.ExperimentVariantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Assignment)
            .WithMany()
            .HasForeignKey(e => e.ExperimentAssignmentId)
            .OnDelete(DeleteBehavior.Restrict); // Preserve results if assignment deleted

        // Index for variant results
        builder.HasIndex(e => e.ExperimentVariantId)
            .HasDatabaseName("IX_ExperimentResults_VariantId");

        // Index for event type queries
        builder.HasIndex(e => new { e.ExperimentVariantId, e.EventType })
            .HasDatabaseName("IX_ExperimentResults_Variant_EventType");

        // Index for time-based analysis
        builder.HasIndex(e => new { e.ExperimentVariantId, e.RecordedAt })
            .HasDatabaseName("IX_ExperimentResults_Variant_Time");

        // Index for assignment-based lookups
        builder.HasIndex(e => e.ExperimentAssignmentId)
            .HasDatabaseName("IX_ExperimentResults_AssignmentId");
    }
}
