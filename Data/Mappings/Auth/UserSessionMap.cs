using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Auth;

namespace SailNexus.Data.Mappings.Auth;

public class UserSessionMap : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        // Table configuration
        builder.ToTable("UserSessions");

        // Primary key
        builder.HasKey(us => us.Id);
        builder.Property(us => us.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(us => us.UserId)
            .IsRequired()
            .HasMaxLength(450);

        // Optional string properties with lengths
        builder.Property(us => us.DeviceInfo).HasMaxLength(500);
        builder.Property(us => us.IpAddress).HasMaxLength(45);
        builder.Property(us => us.UserAgent).HasMaxLength(500);
        builder.Property(us => us.Location).HasMaxLength(100);

        // Default values
        builder.Property(us => us.LastActivity).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(us => us.IsActive).HasDefaultValue(true);
        builder.Property(us => us.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(us => us.UserId)
            .HasDatabaseName("IX_UserSessions_UserId");

        builder.HasIndex(us => us.LastActivity)
            .HasDatabaseName("IX_UserSessions_LastActivity");

        builder.HasIndex(us => us.IsActive)
            .HasDatabaseName("IX_UserSessions_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(us => us.ExpiresAt)
            .HasDatabaseName("IX_UserSessions_ExpiresAt");

        // Composite index for active sessions
        builder.HasIndex(us => new { us.UserId, us.IsActive, us.LastActivity })
            .HasDatabaseName("IX_UserSessions_User_Active_Activity")
            .HasFilter("[IsActive] = 1");
    }
}
