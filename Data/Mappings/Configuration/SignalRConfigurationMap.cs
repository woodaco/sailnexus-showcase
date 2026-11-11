using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class SignalRConfigurationMap : IEntityTypeConfiguration<SignalRConfiguration>
{
    public void Configure(EntityTypeBuilder<SignalRConfiguration> builder)
    {
        builder.ToTable("SignalRConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Connection Limits
        builder.Property(e => e.MaxConnectionsPerUser).HasDefaultValue(10);
        builder.Property(e => e.MaxAdminConnections).HasDefaultValue(20);
        builder.Property(e => e.ConnectionActivityTimeoutMinutes).HasDefaultValue(30);

        // Message Rate Limiting
        builder.Property(e => e.ScraperHubMaxMessagesPerMinute).HasDefaultValue(1000);
        builder.Property(e => e.PriceUpdateThrottleSeconds).HasDefaultValue(30);
        builder.Property(e => e.ScraperStatusThrottleSeconds).HasDefaultValue(2);
        builder.Property(e => e.RecommendationCacheMinutes).HasDefaultValue(5);

        // Price Update Hub
        builder.Property(e => e.SignificantPriceChangeThreshold)
            .HasPrecision(5, 4)
            .HasDefaultValue(0.05m);
        builder.Property(e => e.PriceUpdateCircuitBreakerThreshold).HasDefaultValue(5);
        builder.Property(e => e.PriceUpdateCircuitBreakerTimeoutMinutes).HasDefaultValue(1);

        // Idempotency
        builder.Property(e => e.MaxIdempotencyKeys).HasDefaultValue(10000);
        builder.Property(e => e.IdempotencyKeyTtlMinutes).HasDefaultValue(60);
        builder.Property(e => e.IdempotencyKeyCleanupMinutes).HasDefaultValue(2);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
