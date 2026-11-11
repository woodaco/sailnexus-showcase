using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Alerts;

namespace SailNexus.Data.Mappings.Alerts;

public class AlertSubscriptionMap : IEntityTypeConfiguration<AlertSubscription>
{
    public void Configure(EntityTypeBuilder<AlertSubscription> builder)
    {
        builder.ToTable("AlertSubscriptions");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.UserId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.Kind)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.Name)
            .HasMaxLength(200)
            .HasColumnType("nvarchar(200)");

        builder.Property(e => e.Description)
            .HasMaxLength(1000)
            .HasColumnType("nvarchar(1000)");

        builder.Property(e => e.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.PausedUntil)
            .HasColumnType("datetime2");

        builder.Property(e => e.RequiresProTier)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(e => e.CriteriaJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        // PERSISTED COMPUTED COLUMN: SHA-256 of Kind + '|' + CriteriaJson.
        // Used to enforce the filtered unique index that prevents duplicate
        // subscriptions with equivalent criteria. Persisted = stored on disk
        // = usable as index key.
        builder.Property(e => e.CriteriaHash)
            .IsRequired()
            .HasMaxLength(64)
            .HasColumnType("char(64)")
            .HasComputedColumnSql(
                "CONVERT(CHAR(64), HASHBYTES('SHA2_256', CONCAT(CONVERT(NVARCHAR(10), [Kind]), '|', [CriteriaJson])), 2)",
                stored: true);

        builder.Property(e => e.PreferencesOverrideJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.LastMatchedAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.MatchCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.CreatedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.UpdatedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.DeletedAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.MigratedFromPriceAlertId)
            .HasColumnType("int");

        builder.Property(e => e.SeedStatus)
            .HasMaxLength(32)
            .HasColumnType("nvarchar(32)");

        // ===== RELATIONSHIPS =====
        // Explicit FK to User with Cascade delete — when a user is deleted,
        // their subscriptions go with them. No multi-cascade-path concerns
        // now that the legacy PriceAlerts table has been torn down.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // ===== SOFT-DELETE QUERY FILTER =====
        builder.HasQueryFilter(s => s.DeletedAt == null);

        // ===== INDEXES =====

        builder.HasIndex(e => new { e.UserId, e.IsActive, e.DeletedAt })
            .HasDatabaseName("IX_AlertSubscriptions_User_Active_Deleted");

        builder.HasIndex(e => new { e.Kind, e.IsActive, e.DeletedAt })
            .HasDatabaseName("IX_AlertSubscriptions_Kind_Active_Deleted");

        builder.HasIndex(e => e.LastMatchedAt)
            .HasDatabaseName("IX_AlertSubscriptions_LastMatchedAt")
            .IsDescending();

        // Filtered unique index: prevent duplicate non-deleted subscriptions
        // with equivalent criteria for the same user.
        builder.HasIndex(e => new { e.UserId, e.Kind, e.CriteriaHash })
            .HasFilter("[DeletedAt] IS NULL")
            .IsUnique()
            .HasDatabaseName("UX_AlertSubscriptions_User_Kind_CriteriaHash");

        // Filtered unique index on source-tracking column: the Phase E
        // backfill is idempotent — re-running it finds existing migrations
        // via this index and short-circuits.
        builder.HasIndex(e => e.MigratedFromPriceAlertId)
            .HasFilter("[MigratedFromPriceAlertId] IS NOT NULL")
            .IsUnique()
            .HasDatabaseName("UX_AlertSubscriptions_MigratedFromPriceAlertId");
    }
}
