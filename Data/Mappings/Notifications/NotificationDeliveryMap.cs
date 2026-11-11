using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class NotificationDeliveryMap : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd()
            .HasColumnType("bigint");

        builder.Property(e => e.NotificationEventId)
            .IsRequired()
            .HasColumnType("bigint");

        builder.Property(e => e.Channel)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.Status)
            .IsRequired()
            .HasConversion<byte>()
            .HasDefaultValue(DeliveryStatus.Pending);

        builder.Property(e => e.SkipReason)
            .HasMaxLength(128)
            .HasColumnType("nvarchar(128)");

        builder.Property(e => e.AttemptCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.FirstAttemptAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.LastAttemptAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.NextAttemptAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.SentAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.LastError)
            .HasMaxLength(1000)
            .HasColumnType("nvarchar(1000)");

        builder.Property(e => e.ProviderMessageId)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.DigestBatchId)
            .HasColumnType("bigint");

        // ===== RELATIONSHIPS =====

        builder.HasOne<NotificationEvent>()
            .WithMany()
            .HasForeignKey(e => e.NotificationEventId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.DigestBatch)
            .WithMany()
            .HasForeignKey(e => e.DigestBatchId)
            .OnDelete(DeleteBehavior.SetNull);

        // ===== INDEXES =====

        builder.HasIndex(e => e.NotificationEventId)
            .HasDatabaseName("IX_NotificationDeliveries_EventId");

        // Dispatcher scan: only looks at Pending rows ready for retry.
        builder.HasIndex(e => new { e.Status, e.NextAttemptAt })
            .HasFilter("[Status] = 0 AND [DigestBatchId] IS NULL")
            .HasDatabaseName("IX_NotificationDeliveries_Dispatcher_Scan");

        builder.HasIndex(e => e.DigestBatchId)
            .HasFilter("[DigestBatchId] IS NOT NULL")
            .HasDatabaseName("IX_NotificationDeliveries_DigestBatchId");
    }
}
