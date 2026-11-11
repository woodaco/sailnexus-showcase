using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.FeatureFlags;

namespace SailNexus.Data.Mappings.FeatureFlags;

public class FeatureFlagAuditEntryMap : IEntityTypeConfiguration<FeatureFlagAuditEntry>
{
    public void Configure(EntityTypeBuilder<FeatureFlagAuditEntry> builder)
    {
        builder.ToTable("FeatureFlagAuditEntries");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.FlagName)
            .IsRequired()
            .HasMaxLength(128)
            .HasColumnType("nvarchar(128)");

        builder.Property(e => e.OldValue)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.NewValue)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ChangedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ChangedByUserId)
            .HasMaxLength(64)
            .HasColumnType("nvarchar(64)");

        builder.Property(e => e.ChangedByUserName)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.Reason)
            .HasMaxLength(1024)
            .HasColumnType("nvarchar(1024)");

        builder.HasIndex(e => new { e.FlagName, e.ChangedAtUtc })
            .HasDatabaseName("IX_FeatureFlagAuditEntries_Flag_Changed")
            .IsDescending(false, true);

        builder.HasIndex(e => e.ChangedAtUtc)
            .HasDatabaseName("IX_FeatureFlagAuditEntries_Changed")
            .IsDescending(true);
    }
}
