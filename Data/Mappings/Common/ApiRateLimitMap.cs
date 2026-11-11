using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Common;

namespace SailNexus.Data.Mappings.Common;

public class ApiRateLimitMap : IEntityTypeConfiguration<ApiRateLimit>
{
    public void Configure(EntityTypeBuilder<ApiRateLimit> builder)
    {
        // Table configuration
        builder.ToTable("ApiRateLimits");

        // Primary key
        builder.HasKey(arl => arl.Id);
        builder.Property(arl => arl.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(arl => arl.Endpoint)
            .IsRequired()
            .HasMaxLength(200);

        // Optional string properties with lengths
        builder.Property(arl => arl.UserId).HasMaxLength(450);
        builder.Property(arl => arl.IpAddress).HasMaxLength(45);
        builder.Property(arl => arl.BlockReason).HasMaxLength(500);
        builder.Property(arl => arl.RateLimitType).HasMaxLength(50);

        // Default values
        builder.Property(arl => arl.RequestCount).HasDefaultValue(1);
        builder.Property(arl => arl.WindowStart).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(arl => arl.IsBlocked).HasDefaultValue(false);

        // Indexes for performance
        builder.HasIndex(arl => arl.UserId)
            .HasDatabaseName("IX_ApiRateLimits_UserId");

        builder.HasIndex(arl => arl.IpAddress)
            .HasDatabaseName("IX_ApiRateLimits_IpAddress");

        builder.HasIndex(arl => arl.Endpoint)
            .HasDatabaseName("IX_ApiRateLimits_Endpoint");

        builder.HasIndex(arl => arl.WindowStart)
            .HasDatabaseName("IX_ApiRateLimits_WindowStart");

        builder.HasIndex(arl => arl.IsBlocked)
            .HasDatabaseName("IX_ApiRateLimits_IsBlocked")
            .HasFilter("[IsBlocked] = 1");

        // Composite indexes for rate limiting queries
        builder.HasIndex(arl => new { arl.UserId, arl.Endpoint, arl.WindowStart })
            .HasDatabaseName("IX_ApiRateLimits_User_Endpoint_Window");

        builder.HasIndex(arl => new { arl.IpAddress, arl.Endpoint, arl.WindowStart })
            .HasDatabaseName("IX_ApiRateLimits_IP_Endpoint_Window");
    }
}
