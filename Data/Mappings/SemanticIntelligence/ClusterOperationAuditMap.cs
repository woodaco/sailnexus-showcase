using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public sealed class ClusterOperationAuditMap : IEntityTypeConfiguration<ClusterOperationAudit>
{
    public void Configure(EntityTypeBuilder<ClusterOperationAudit> builder)
    {
        builder.ToTable("ClusterOperationAudits");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Operation).HasMaxLength(40).IsRequired();
        builder.Property(e => e.ActorUserId).HasMaxLength(450).IsRequired();
        builder.Property(e => e.ClusterKeyBefore).HasMaxLength(80);
        builder.Property(e => e.ClusterKeyAfter).HasMaxLength(80);
        builder.Property(e => e.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(e => e.OccurredAt).HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(e => e.OccurredAt)
            .HasDatabaseName("IX_ClusterOperationAudits_OccurredAt")
            .IsDescending();

        builder.HasIndex(e => e.AnalysisResultId)
            .HasDatabaseName("IX_ClusterOperationAudits_AnalysisId");
    }
}
