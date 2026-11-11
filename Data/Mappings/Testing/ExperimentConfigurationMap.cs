using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Testing;

namespace SailNexus.Data.Mappings.Testing;

public class ExperimentConfigurationMap : IEntityTypeConfiguration<ExperimentConfiguration>
{
    public void Configure(EntityTypeBuilder<ExperimentConfiguration> builder)
    {
        builder.ToTable("ExperimentConfigurations");
        builder.HasKey(e => e.Id);

        // Configure string properties with max lengths
        builder.Property(e => e.ExperimentId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.ExperimentName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(1000);

        builder.Property(e => e.TargetMetric)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.CreatedBy)
            .HasMaxLength(100);

        // Configure decimal precision
        builder.Property(e => e.TrafficAllocation)
            .HasPrecision(5, 4);

        // Configure datetime defaults
        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Unique constraint on experiment ID
        builder.HasIndex(e => e.ExperimentId)
            .IsUnique()
            .HasDatabaseName("IX_ExperimentConfigurations_ExperimentId");

        // Index for status queries
        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_ExperimentConfigurations_Status");

        // Composite index for active experiments
        builder.HasIndex(e => new { e.Status, e.StartDate, e.EndDate })
            .HasDatabaseName("IX_ExperimentConfigurations_Active");
    }
}
