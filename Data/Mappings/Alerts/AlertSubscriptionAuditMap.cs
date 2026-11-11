using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Alerts;

namespace SailNexus.Data.Mappings.Alerts;

public class AlertSubscriptionAuditMap : IEntityTypeConfiguration<AlertSubscriptionAudit>
{
    public void Configure(EntityTypeBuilder<AlertSubscriptionAudit> builder)
    {
        builder.ToTable("AlertSubscriptionAudits");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.AlertSubscriptionId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.ChangedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ChangedBy)
            .HasColumnType("int");

        builder.Property(e => e.ChangeType)
            .IsRequired()
            .HasMaxLength(32)
            .HasColumnType("nvarchar(32)");

        builder.Property(e => e.BeforeJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.AfterJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Reason)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        // ===== RELATIONSHIPS =====

        builder.HasOne<AlertSubscription>()
            .WithMany()
            .HasForeignKey(e => e.AlertSubscriptionId)
            .OnDelete(DeleteBehavior.Cascade);

        // ChangedBy is nullable (system / backfill jobs leave it null). Use
        // SetNull so audit rows survive user deletion without cascade-path
        // collisions with the primary AlertSubscription → User cascade.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.ChangedBy)
            .OnDelete(DeleteBehavior.SetNull);

        // ===== INDEXES =====

        builder.HasIndex(e => new { e.AlertSubscriptionId, e.ChangedAt })
            .HasDatabaseName("IX_AlertSubscriptionAudits_Sub_ChangedAt")
            .IsDescending(false, true);
    }
}
