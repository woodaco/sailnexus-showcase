using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class CacheConfigurationMap : IEntityTypeConfiguration<CacheConfiguration>
{
    public void Configure(EntityTypeBuilder<CacheConfiguration> builder)
    {
        builder.ToTable("CacheConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Configuration Cache
        builder.Property(e => e.LlmConfigCacheMinutes).HasDefaultValue(5);
        builder.Property(e => e.SubscriptionLimitsCacheMinutes).HasDefaultValue(1);
        builder.Property(e => e.AdminSubscriptionCacheMinutes).HasDefaultValue(5);
        builder.Property(e => e.DatabaseConfigCacheMinutes).HasDefaultValue(5);

        // Data Cache
        builder.Property(e => e.IpGeolocationCacheHours).HasDefaultValue(24);
        builder.Property(e => e.BoatDiscoveryCacheHours).HasDefaultValue(1);
        builder.Property(e => e.PasswordBreachCacheHours).HasDefaultValue(1);

        // Recommendation Cache
        builder.Property(e => e.RecommendationHubCacheMinutes).HasDefaultValue(15);
        builder.Property(e => e.RecommendationMemoryCacheMinutes).HasDefaultValue(10);
        builder.Property(e => e.RecommendationRedisCacheHours).HasDefaultValue(1);

        // LLM Cache
        builder.Property(e => e.LlmMarketContextCacheMinutes).HasDefaultValue(15);
        builder.Property(e => e.LlmRecommendationInsightsCacheMinutes).HasDefaultValue(10);
        builder.Property(e => e.LlmAiAnalysisCacheHours).HasDefaultValue(1);
        builder.Property(e => e.LlmBoatResearchCacheHours).HasDefaultValue(24);
        builder.Property(e => e.LlmDefaultCacheMinutes).HasDefaultValue(30);

        // Security Cache
        builder.Property(e => e.SecurityMetricsCacheHours).HasDefaultValue(24);
        builder.Property(e => e.MfaSetupSecretCacheMinutes).HasDefaultValue(10);
        builder.Property(e => e.MfaChallengeCacheMinutes).HasDefaultValue(5);
        builder.Property(e => e.MfaFailureCacheHours).HasDefaultValue(1);

        // Statistics Cache
        builder.Property(e => e.JobStatisticsCacheMinutes).HasDefaultValue(5);
        builder.Property(e => e.RateLimitStatsCacheHours).HasDefaultValue(1);
        builder.Property(e => e.SemanticConfigCacheHours).HasDefaultValue(24);

        // Scraper Cache
        builder.Property(e => e.ScraperStatusCacheMinutes).HasDefaultValue(1);
        builder.Property(e => e.ScraperHealthCacheMinutes).HasDefaultValue(15);
        builder.Property(e => e.PriceUpdateTimestampCacheMinutes).HasDefaultValue(10);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
