using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.DataQuality;

namespace SailNexus.Data.Mappings.DataQuality;

public class DataQualityMetricMap : IEntityTypeConfiguration<DataQualityMetric>
{
    public void Configure(EntityTypeBuilder<DataQualityMetric> builder)
    {
        // Table configuration
        builder.ToTable("DataQualityMetrics");

        // Primary key
        builder.HasKey(dqm => dqm.Id);
        builder.Property(dqm => dqm.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(dqm => dqm.EntityType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(dqm => dqm.EntityId)
            .IsRequired();

        // Decimal properties with precision
        builder.Property(dqm => dqm.QualityScore).HasPrecision(5, 2);
        builder.Property(dqm => dqm.CompletenessScore).HasPrecision(5, 2);
        builder.Property(dqm => dqm.AccuracyScore).HasPrecision(5, 2);
        builder.Property(dqm => dqm.ConsistencyScore).HasPrecision(5, 2);
        builder.Property(dqm => dqm.TimelinessScore).HasPrecision(5, 2);

        // Optional string properties with lengths
        builder.Property(dqm => dqm.EvaluatedBy).HasMaxLength(100);

        // JSON properties
        builder.Property(dqm => dqm.Issues).HasColumnType("nvarchar(max)");
        builder.Property(dqm => dqm.Recommendations).HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(dqm => dqm.LastEvaluated).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(dqm => dqm.Version).HasDefaultValue(1);

        // Indexes for performance
        builder.HasIndex(dqm => new { dqm.EntityType, dqm.EntityId })
            .HasDatabaseName("IX_DataQualityMetrics_Entity")
            .IsUnique();

        builder.HasIndex(dqm => dqm.QualityScore)
            .HasDatabaseName("IX_DataQualityMetrics_QualityScore");

        builder.HasIndex(dqm => dqm.LastEvaluated)
            .HasDatabaseName("IX_DataQualityMetrics_LastEvaluated");

        builder.HasIndex(dqm => dqm.NextEvaluationDue)
            .HasDatabaseName("IX_DataQualityMetrics_NextEvaluationDue");

        // Composite index for reporting queries
        builder.HasIndex(dqm => new { dqm.EntityType, dqm.QualityScore, dqm.LastEvaluated })
            .HasDatabaseName("IX_DataQualityMetrics_Type_Score_Date");
    }
}
