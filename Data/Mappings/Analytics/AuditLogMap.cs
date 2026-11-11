using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class AuditLogMap : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        // Table configuration
        builder.ToTable("AuditLogs");

        // Primary key
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(a => a.Action)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(a => a.EntityType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(a => a.Severity)
            .HasMaxLength(20)
            .HasDefaultValue("LOW");

        // Optional string properties with lengths
        builder.Property(a => a.UserId).HasMaxLength(450);
        builder.Property(a => a.UserEmail).HasMaxLength(256);
        builder.Property(a => a.IpAddress).HasMaxLength(45);
        builder.Property(a => a.UserAgent).HasMaxLength(500);

        // JSON properties
        builder.Property(a => a.Details).HasColumnType("nvarchar(max)");
        builder.Property(a => a.OldValues).HasColumnType("nvarchar(max)");
        builder.Property(a => a.NewValues).HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(a => a.Timestamp).HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(a => a.EntityType)
            .HasDatabaseName("IX_AuditLogs_EntityType");

        builder.HasIndex(a => a.EntityId)
            .HasDatabaseName("IX_AuditLogs_EntityId");

        builder.HasIndex(a => a.UserId)
            .HasDatabaseName("IX_AuditLogs_UserId");

        builder.HasIndex(a => a.Timestamp)
            .HasDatabaseName("IX_AuditLogs_Timestamp");

        builder.HasIndex(a => a.Action)
            .HasDatabaseName("IX_AuditLogs_Action");

        builder.HasIndex(a => a.Severity)
            .HasDatabaseName("IX_AuditLogs_Severity");

        // Composite index for common queries
        builder.HasIndex(a => new { a.EntityType, a.EntityId, a.Timestamp })
            .HasDatabaseName("IX_AuditLogs_Entity_Timestamp");
    }
}
