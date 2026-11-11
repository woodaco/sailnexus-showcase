using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class AdminAuditMap : IEntityTypeConfiguration<AdminAudit>
{
    public void Configure(EntityTypeBuilder<AdminAudit> builder)
    {
        builder.ToTable("AdminAudit");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.UserId)
            .IsRequired()
            .HasMaxLength(450)
            .HasColumnType("nvarchar(450)");

        builder.Property(e => e.UserEmail)
            .IsRequired()
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.Action)
            .IsRequired()
            .HasMaxLength(100)
            .HasColumnType("nvarchar(100)");

        builder.Property(e => e.EntityType)
            .IsRequired()
            .HasMaxLength(100)
            .HasColumnType("nvarchar(100)");

        builder.Property(e => e.EntityId)
            .HasColumnType("int");

        builder.Property(e => e.OldValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.NewValues)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.IpAddress)
            .HasMaxLength(45)
            .HasColumnType("nvarchar(45)");

        builder.Property(e => e.UserAgent)
            .HasMaxLength(500)
            .HasColumnType("nvarchar(500)");

        builder.Property(e => e.Timestamp)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.Reason)
            .HasMaxLength(1000)
            .HasColumnType("nvarchar(1000)");

        builder.Property(e => e.Details)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.IsSuccessful)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.ErrorMessage)
            .HasMaxLength(2000)
            .HasColumnType("nvarchar(2000)");

        // Configure indexes for performance
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_AdminAudit_UserId");

        builder.HasIndex(e => e.Timestamp)
            .HasDatabaseName("IX_AdminAudit_Timestamp");

        builder.HasIndex(e => e.Action)
            .HasDatabaseName("IX_AdminAudit_Action");

        builder.HasIndex(e => e.EntityType)
            .HasDatabaseName("IX_AdminAudit_EntityType");

        builder.HasIndex(e => e.IsSuccessful)
            .HasDatabaseName("IX_AdminAudit_IsSuccessful");

        builder.HasIndex(e => new { e.EntityType, e.EntityId })
            .HasDatabaseName("IX_AdminAudit_EntityType_EntityId");

        builder.HasIndex(e => new { e.UserId, e.Timestamp })
            .HasDatabaseName("IX_AdminAudit_UserId_Timestamp");

        builder.HasIndex(e => new { e.Action, e.Timestamp })
            .HasDatabaseName("IX_AdminAudit_Action_Timestamp");
    }
}
