using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class NotificationPreferencesMap : IEntityTypeConfiguration<NotificationPreferences>
{
    public void Configure(EntityTypeBuilder<NotificationPreferences> builder)
    {
        builder.ToTable("NotificationPreferences");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd();

        builder.Property(e => e.UserId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.GlobalJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.Property(e => e.PerKindJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.Property(e => e.QuietHoursStart)
            .HasColumnType("time");

        builder.Property(e => e.QuietHoursEnd)
            .HasColumnType("time");

        builder.Property(e => e.QuietHoursBehavior)
            .IsRequired()
            .HasConversion<byte>()
            .HasDefaultValue(QuietHoursBehavior.Suppress);

        builder.Property(e => e.TimeZone)
            .IsRequired()
            .HasMaxLength(64)
            .HasColumnType("nvarchar(64)")
            .HasDefaultValue("UTC");

        builder.Property(e => e.Email)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.PhoneE164)
            .HasMaxLength(32)
            .HasColumnType("nvarchar(32)");

        builder.Property(e => e.AutoWatchFavorites)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.AutoAlertFavoriteModels)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(e => e.UpdatedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // ===== RELATIONSHIPS =====

        // 1:1 with User, cascade delete.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // ===== INDEXES =====

        // 1:1 with User — unique UserId enforces the constraint.
        builder.HasIndex(e => e.UserId)
            .IsUnique()
            .HasDatabaseName("UX_NotificationPreferences_UserId");
    }
}
