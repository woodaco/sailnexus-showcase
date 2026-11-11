using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticConfigChangeAuditMap : IEntityTypeConfiguration<SemanticConfigChangeAudit>
{
    public void Configure(EntityTypeBuilder<SemanticConfigChangeAudit> builder)
    {
        builder.ToTable("SemanticConfigChangeAudits");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.UserId).HasMaxLength(450);
        builder.Property(e => e.ChangeType).HasMaxLength(50).IsRequired();
        builder.Property(e => e.PayloadJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(e => e.ResultingAnalysisId).HasMaxLength(100);
        builder.Property(e => e.ErrorMessage).HasMaxLength(1000);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Most queries: "show audit history for an actor" or "find audits in a window".
        builder.HasIndex(e => new { e.UserId, e.CreatedAt })
            .HasDatabaseName("IX_SemanticConfigChangeAudits_UserId_CreatedAt");

        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_SemanticConfigChangeAudits_CreatedAt");
    }
}
