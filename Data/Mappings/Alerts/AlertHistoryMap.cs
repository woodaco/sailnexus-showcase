using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Alerts;

namespace SailNexus.Data.Mappings.Alerts;

public class AlertHistoryMap : IEntityTypeConfiguration<AlertHistory>
{
    public void Configure(EntityTypeBuilder<AlertHistory> builder)
    {
        builder.ToTable("AlertHistory");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.AlertId)
            .IsRequired();

        builder.Property(e => e.TriggeredAt)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(e => e.Message)
            .IsRequired()
            .HasMaxLength(2000)
            .HasColumnType("nvarchar(2000)");

        builder.Property(e => e.CurrentValue)
            .IsRequired()
            .HasColumnType("float");

        builder.Property(e => e.ThresholdValue)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.Severity)
            .IsRequired()
            .HasMaxLength(50)
            .HasColumnType("nvarchar(50)");

        builder.Property(e => e.NotificationSent)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(e => e.NotificationError)
            .HasMaxLength(1000)
            .HasColumnType("nvarchar(1000)");

        // Configure relationship to ScraperAlert
        builder.HasOne(e => e.Alert)
            .WithMany()
            .HasForeignKey(e => e.AlertId)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure indexes for performance
        builder.HasIndex(e => e.AlertId)
            .HasDatabaseName("IX_AlertHistory_AlertId");

        builder.HasIndex(e => e.TriggeredAt)
            .HasDatabaseName("IX_AlertHistory_TriggeredAt");

        builder.HasIndex(e => e.Severity)
            .HasDatabaseName("IX_AlertHistory_Severity");

        builder.HasIndex(e => new { e.AlertId, e.TriggeredAt })
            .HasDatabaseName("IX_AlertHistory_AlertId_TriggeredAt");
    }
}
