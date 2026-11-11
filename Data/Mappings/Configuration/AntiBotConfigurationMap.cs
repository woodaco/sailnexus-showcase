using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class AntiBotConfigurationMap : IEntityTypeConfiguration<AntiBotConfiguration>
{
    public void Configure(EntityTypeBuilder<AntiBotConfiguration> builder)
    {
        builder.ToTable("AntiBotConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Fetch Strategy
        builder.Property(e => e.DefaultFetchStrategy)
            .HasMaxLength(32)
            .HasDefaultValue("Auto");
        builder.Property(e => e.EnableSessionWarmup).HasDefaultValue(true);
        builder.Property(e => e.WarmupTimeoutMs).HasDefaultValue(10000);

        // Session Pool
        builder.Property(e => e.SessionTtlSeconds).HasDefaultValue(1500);
        builder.Property(e => e.MaxSessionsPerDomain).HasDefaultValue(3);

        // Rate Limiting
        builder.Property(e => e.RateLimitMinDelayMs).HasDefaultValue(1500);
        builder.Property(e => e.RateLimitMaxDelayMs).HasDefaultValue(4000);
        builder.Property(e => e.RateLimitMaxConcurrentPerDomain).HasDefaultValue(2);

        // Circuit Breaker
        builder.Property(e => e.CircuitBreakerOpenSeconds).HasDefaultValue(60);
        builder.Property(e => e.CircuitBreakerBotDetectionOpenSeconds).HasDefaultValue(300);
        builder.Property(e => e.CircuitBreakerGeoBlockOpenSeconds).HasDefaultValue(0);
        builder.Property(e => e.CircuitBreakerCloudflareOpenSeconds).HasDefaultValue(120);
        builder.Property(e => e.CircuitBreakerRateLimitOpenSeconds).HasDefaultValue(180);

        // Strategy Learner
        builder.Property(e => e.StrategyLearnerTtlSeconds).HasDefaultValue(3600);

        // Fetch Timeouts (Python anti-bot HTTP transport)
        builder.Property(e => e.FetchTimeoutBaseMs).HasDefaultValue(60000);
        builder.Property(e => e.FetchTimeoutCapMs).HasDefaultValue(120000);
        builder.Property(e => e.FetchHttpBufferMs).HasDefaultValue(30000);
        builder.Property(e => e.DirectHttpConnectTimeoutMs).HasDefaultValue(15000);
        builder.Property(e => e.FlareSolverrCreateSessionTimeoutMs).HasDefaultValue(30000);
        builder.Property(e => e.FlareSolverrDestroySessionTimeoutMs).HasDefaultValue(15000);
        builder.Property(e => e.FlareSolverrListSessionsTimeoutMs).HasDefaultValue(10000);
        builder.Property(e => e.FlareSolverrHealthCheckTimeoutMs).HasDefaultValue(5000);

        // Session Pool Background Maintenance
        builder.Property(e => e.SessionCleanupIntervalSeconds).HasDefaultValue(60);

        // Circuit Breaker Failure Thresholds
        builder.Property(e => e.CircuitBreakerGenericFailureThreshold).HasDefaultValue(5);
        builder.Property(e => e.CircuitBreakerCloudflareFailureThreshold).HasDefaultValue(5);
        builder.Property(e => e.CircuitBreakerBotDetectionFailureThreshold).HasDefaultValue(3);
        builder.Property(e => e.CircuitBreakerGeoBlockFailureThreshold).HasDefaultValue(2);
        builder.Property(e => e.CircuitBreakerRateLimitFailureThreshold).HasDefaultValue(2);

        // Domain policy JSON blobs
        builder.Property(e => e.DomainTimeoutMultipliersJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();
        builder.Property(e => e.ProtectedDomainsJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();
        builder.Property(e => e.DomainProxyRequirementsJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        // User Agent Registry
        builder.Property(e => e.CurrentChromeUaWindows).HasMaxLength(512).IsRequired();
        builder.Property(e => e.CurrentChromeUaMac).HasMaxLength(512).IsRequired();
        builder.Property(e => e.CurrentFirefoxUaWindows).HasMaxLength(512).IsRequired();

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
