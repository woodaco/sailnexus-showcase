using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class NotificationEventMap : IEntityTypeConfiguration<NotificationEvent>
{
    public void Configure(EntityTypeBuilder<NotificationEvent> builder)
    {
        builder.ToTable("NotificationEvents");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd()
            .HasColumnType("bigint");

        builder.Property(e => e.UserId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.AlertSubscriptionId)
            .HasColumnType("int");

        builder.Property(e => e.Kind)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.Severity)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.TriggerEventType)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.CatalogDomainEventId)
            .HasColumnType("bigint");

        builder.Property(e => e.PrimaryBoatListingId)
            .HasColumnType("int");

        builder.Property(e => e.MatchedBoatIdsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MatchCount)
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(e => e.MatchScore)
            .HasPrecision(5, 4);

        builder.Property(e => e.DedupKey)
            .IsRequired()
            .HasMaxLength(128)
            .HasColumnType("nvarchar(128)");

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(200)
            .HasColumnType("nvarchar(200)");

        builder.Property(e => e.Body)
            .IsRequired()
            .HasMaxLength(2000)
            .HasColumnType("nvarchar(2000)");

        builder.Property(e => e.PayloadJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.Property(e => e.CreatedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ReadAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.DismissedAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.PinnedAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.RolledUpIntoId)
            .HasColumnType("bigint");

        builder.Property(e => e.MigratedFromPriceAlertHistoryId)
            .HasColumnType("bigint");

        builder.Property(e => e.MigratedFromNotificationId)
            .HasColumnType("int");

        // ===== RELATIONSHIPS =====

        // User FK — Restrict instead of Cascade to avoid SQL Server's
        // "multiple cascade paths" error (User → AlertSubscription → ... and
        // User → NotificationEvents both cascade). Application code handles
        // cleanup when a user is deleted.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AlertSubscription>()
            .WithMany()
            .HasForeignKey(e => e.AlertSubscriptionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<CatalogDomainEvent>()
            .WithMany()
            .HasForeignKey(e => e.CatalogDomainEventId)
            .OnDelete(DeleteBehavior.SetNull);

        // PrimaryBoatListingId is intentionally kept as a bare int column
        // without an FK — a notification survives its source boat being
        // removed from the catalog (that's the point of ListingRemoved
        // events). Referential soundness lives at the matcher layer.

        builder.HasOne<NotificationEvent>()
            .WithMany()
            .HasForeignKey(e => e.RolledUpIntoId)
            .OnDelete(DeleteBehavior.NoAction);

        // ===== INDEXES =====

        // Inbox feed query.
        builder.HasIndex(e => new { e.UserId, e.DismissedAt, e.CreatedAt })
            .HasDatabaseName("IX_NotificationEvents_Inbox_Feed")
            .IsDescending(false, false, true);

        // Unread badge count — filtered index so it's tiny.
        builder.HasIndex(e => new { e.UserId, e.CreatedAt })
            .HasFilter("[ReadAt] IS NULL AND [DismissedAt] IS NULL")
            .HasDatabaseName("IX_NotificationEvents_Unread")
            .IsDescending(false, true);

        // Per-subscription timeline.
        builder.HasIndex(e => new { e.AlertSubscriptionId, e.CreatedAt })
            .HasDatabaseName("IX_NotificationEvents_Sub_Timeline")
            .IsDescending(false, true);

        // Idempotency: re-processing the same event hits this unique and is
        // silently skipped by the matcher. Filtered on non-null subscription
        // id — System-kind events (AlertSubscriptionId = null) bypass the
        // dedup constraint since their uniqueness is enforced elsewhere.
        builder.HasIndex(e => new { e.AlertSubscriptionId, e.DedupKey })
            .IsUnique()
            .HasFilter("[AlertSubscriptionId] IS NOT NULL")
            .HasDatabaseName("UX_NotificationEvents_Sub_DedupKey");

        // FK index for catalog domain event lookups.
        builder.HasIndex(e => e.CatalogDomainEventId)
            .HasFilter("[CatalogDomainEventId] IS NOT NULL")
            .HasDatabaseName("IX_NotificationEvents_CatalogDomainEventId");

        // FK index for roll-up parent lookups.
        builder.HasIndex(e => e.RolledUpIntoId)
            .HasFilter("[RolledUpIntoId] IS NOT NULL")
            .HasDatabaseName("IX_NotificationEvents_RolledUpIntoId");

        // Backfill source tracking indexes — idempotent re-run.
        builder.HasIndex(e => e.MigratedFromPriceAlertHistoryId)
            .HasFilter("[MigratedFromPriceAlertHistoryId] IS NOT NULL")
            .IsUnique()
            .HasDatabaseName("UX_NotificationEvents_MigFromHistory");

        builder.HasIndex(e => e.MigratedFromNotificationId)
            .HasFilter("[MigratedFromNotificationId] IS NOT NULL")
            .IsUnique()
            .HasDatabaseName("UX_NotificationEvents_MigFromNotification");
    }
}
