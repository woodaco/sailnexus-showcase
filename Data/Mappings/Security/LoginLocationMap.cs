using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Security;

namespace SailNexus.Data.Mappings.Security;

/// <summary>
/// Entity configuration for LoginLocation table.
/// Optimized for geographical anomaly detection queries.
/// </summary>
public class LoginLocationMap : IEntityTypeConfiguration<LoginLocation>
{
    public void Configure(EntityTypeBuilder<LoginLocation> builder)
    {
        // Table configuration
        builder.ToTable("LoginLocations");

        // Primary key
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedOnAdd();

        // User ID - required for tracking user login patterns
        builder.Property(l => l.UserId)
            .IsRequired()
            .HasMaxLength(450);

        // IP Address - required
        builder.Property(l => l.IpAddress)
            .IsRequired()
            .HasMaxLength(45);

        // Geographic coordinates
        builder.Property(l => l.Latitude)
            .HasPrecision(10, 7);

        builder.Property(l => l.Longitude)
            .HasPrecision(10, 7);

        // Location details
        builder.Property(l => l.City)
            .HasMaxLength(100);

        builder.Property(l => l.Region)
            .HasMaxLength(100);

        builder.Property(l => l.RegionCode)
            .HasMaxLength(10);

        builder.Property(l => l.Country)
            .HasMaxLength(100);

        builder.Property(l => l.CountryCode)
            .HasMaxLength(2);

        builder.Property(l => l.Timezone)
            .HasMaxLength(50);

        builder.Property(l => l.Isp)
            .HasMaxLength(200);

        // User agent
        builder.Property(l => l.UserAgent)
            .HasMaxLength(500);

        // Anomaly information
        builder.Property(l => l.AnomalyReason)
            .HasMaxLength(500);

        // Timestamps
        builder.Property(l => l.LoginTime)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(l => l.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Index for user login history queries (most common query)
        builder.HasIndex(l => new { l.UserId, l.LoginTime })
            .HasDatabaseName("IX_LoginLocations_UserId_LoginTime")
            .IsDescending(false, true);

        // Index for IP address lookups
        builder.HasIndex(l => l.IpAddress)
            .HasDatabaseName("IX_LoginLocations_IpAddress");

        // Index for anomaly detection queries
        builder.HasIndex(l => l.IsFlaggedAsAnomaly)
            .HasDatabaseName("IX_LoginLocations_IsFlaggedAsAnomaly")
            .HasFilter("[IsFlaggedAsAnomaly] = 1");

        // Index for country-based analysis
        builder.HasIndex(l => new { l.UserId, l.CountryCode })
            .HasDatabaseName("IX_LoginLocations_UserId_CountryCode");

        // Index for successful login queries
        builder.HasIndex(l => new { l.UserId, l.IsSuccessful, l.LoginTime })
            .HasDatabaseName("IX_LoginLocations_UserId_Success_LoginTime");

        // Index for VPN/proxy detection queries
        builder.HasIndex(l => new { l.UserId, l.IsVpnOrProxy })
            .HasDatabaseName("IX_LoginLocations_UserId_IsVpnOrProxy")
            .HasFilter("[IsVpnOrProxy] = 1");

        // Composite index for geographical anomaly detection
        builder.HasIndex(l => new { l.UserId, l.Latitude, l.Longitude, l.LoginTime })
            .HasDatabaseName("IX_LoginLocations_UserId_Geo_LoginTime");
    }
}
