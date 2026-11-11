using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Testing;

namespace SailNexus.Data.Mappings.Testing;

public class ExperimentVariantMap : IEntityTypeConfiguration<ExperimentVariant>
{
    public void Configure(EntityTypeBuilder<ExperimentVariant> builder)
    {
        builder.ToTable("ExperimentVariants");
        builder.HasKey(e => e.Id);

        // Configure string properties
        builder.Property(e => e.VariantId)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.VariantName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.Description)
            .HasMaxLength(500);

        // Configure decimal precision
        builder.Property(e => e.TrafficWeight)
            .HasPrecision(5, 4);

        builder.Property(e => e.ConversionRate)
            .HasPrecision(10, 4);

        builder.Property(e => e.AverageMetricValue)
            .HasPrecision(10, 4);

        // Configure datetime defaults
        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships
        builder.HasOne(e => e.Experiment)
            .WithMany(ec => ec.Variants)
            .HasForeignKey(e => e.ExperimentConfigurationId)
            .OnDelete(DeleteBehavior.Cascade);

        // Unique constraint on variant ID within experiment
        builder.HasIndex(e => new { e.ExperimentConfigurationId, e.VariantId })
            .IsUnique()
            .HasDatabaseName("IX_ExperimentVariants_Experiment_VariantId");

        // Index for control variant lookups
        builder.HasIndex(e => new { e.ExperimentConfigurationId, e.IsControl })
            .HasDatabaseName("IX_ExperimentVariants_Control");
    }
}
