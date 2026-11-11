using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Testing;

namespace SailNexus.Data.Mappings.Testing;

public class ExperimentAssignmentMap : IEntityTypeConfiguration<ExperimentAssignment>
{
    public void Configure(EntityTypeBuilder<ExperimentAssignment> builder)
    {
        builder.ToTable("ExperimentAssignments");
        builder.HasKey(e => e.Id);

        // Configure string properties
        builder.Property(e => e.AssignmentHash)
            .HasMaxLength(64);

        // Configure datetime defaults
        builder.Property(e => e.AssignedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.IsActive)
            .HasDefaultValue(true);

        // Configure relationships
        builder.HasOne(e => e.Experiment)
            .WithMany(ec => ec.Assignments)
            .HasForeignKey(e => e.ExperimentConfigurationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.Variant)
            .WithMany()
            .HasForeignKey(e => e.ExperimentVariantId)
            .OnDelete(DeleteBehavior.Restrict); // Prevent deleting variant with assignments

        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Unique constraint: one assignment per user per experiment
        builder.HasIndex(e => new { e.ExperimentConfigurationId, e.UserId })
            .IsUnique()
            .HasDatabaseName("IX_ExperimentAssignments_Experiment_User");

        // Index for user assignment lookups
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_ExperimentAssignments_UserId");

        // Index for variant assignment counts
        builder.HasIndex(e => new { e.ExperimentVariantId, e.IsActive })
            .HasDatabaseName("IX_ExperimentAssignments_Variant_Active");
    }
}
