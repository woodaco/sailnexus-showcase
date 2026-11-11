using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class UserDeviceEntityMap : IEntityTypeConfiguration<UserDeviceEntity>
{
    public void Configure(EntityTypeBuilder<UserDeviceEntity> builder)
    {
        // Table configuration
        builder.ToTable("UserDevices");

        // Primary key
        builder.HasKey(ud => ud.Id);
        builder.Property(ud => ud.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(ud => ud.UserId)
            .IsRequired()
            .HasMaxLength(450); // Standard ASP.NET Identity UserId length

        builder.Property(ud => ud.DeviceType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(ud => ud.DeviceToken)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(ud => ud.FcmToken)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(ud => ud.DeviceId)
            .IsRequired()
            .HasMaxLength(200);

        // Optional string properties with lengths
        builder.Property(ud => ud.DeviceName).HasMaxLength(200);
        builder.Property(ud => ud.Platform).HasMaxLength(50);
        builder.Property(ud => ud.AppVersion).HasMaxLength(50);
        builder.Property(ud => ud.OsVersion).HasMaxLength(50);

        // Default values
        builder.Property(ud => ud.IsActive).HasDefaultValue(true);
        builder.Property(ud => ud.LastSeen).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(ud => ud.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(ud => ud.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(ud => ud.UserId)
            .HasDatabaseName("IX_UserDevices_UserId");

        builder.HasIndex(ud => ud.DeviceType)
            .HasDatabaseName("IX_UserDevices_DeviceType");

        builder.HasIndex(ud => ud.DeviceToken)
            .HasDatabaseName("IX_UserDevices_DeviceToken")
            .IsUnique();

        builder.HasIndex(ud => ud.FcmToken)
            .HasDatabaseName("IX_UserDevices_FcmToken");

        builder.HasIndex(ud => ud.DeviceId)
            .HasDatabaseName("IX_UserDevices_DeviceId");

        builder.HasIndex(ud => ud.IsActive)
            .HasDatabaseName("IX_UserDevices_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(ud => ud.LastSeen)
            .HasDatabaseName("IX_UserDevices_LastSeen");

        builder.HasIndex(ud => ud.CreatedAt)
            .HasDatabaseName("IX_UserDevices_CreatedAt");

        // Composite indexes for common queries
        builder.HasIndex(ud => new { ud.UserId, ud.DeviceType })
            .HasDatabaseName("IX_UserDevices_UserId_DeviceType");

        builder.HasIndex(ud => new { ud.UserId, ud.IsActive })
            .HasDatabaseName("IX_UserDevices_UserId_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(ud => new { ud.IsActive, ud.LastSeen })
            .HasDatabaseName("IX_UserDevices_IsActive_LastSeen")
            .HasFilter("[IsActive] = 1");

        // Unique constraint to prevent duplicate device registrations
        builder.HasIndex(ud => new { ud.UserId, ud.DeviceId })
            .HasDatabaseName("IX_UserDevices_UserId_DeviceId_Unique")
            .IsUnique();
    }
}
