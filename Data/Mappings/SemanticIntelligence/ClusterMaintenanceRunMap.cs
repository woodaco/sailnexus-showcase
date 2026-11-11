using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public sealed class ClusterMaintenanceRunMap : IEntityTypeConfiguration<ClusterMaintenanceRun>
{
    public void Configure(EntityTypeBuilder<ClusterMaintenanceRun> builder)
    {
        builder.ToTable("ClusterMaintenanceRuns");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Kind).HasConversion<int>().IsRequired();
        builder.Property(e => e.Status).HasConversion<int>().IsRequired();
        builder.Property(e => e.StartedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.TriggeredByUserId).HasMaxLength(450).IsRequired();
        builder.Property(e => e.Scope).HasMaxLength(20);
        builder.Property(e => e.Notes).HasMaxLength(2000);
        builder.Property(e => e.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(e => e.StartedAt)
            .HasDatabaseName("IX_ClusterMaintenanceRuns_StartedAt")
            .IsDescending();

        builder.HasIndex(e => new { e.Kind, e.StartedAt })
            .HasDatabaseName("IX_ClusterMaintenanceRuns_Kind_StartedAt")
            .IsDescending(false, true);
    }
}
