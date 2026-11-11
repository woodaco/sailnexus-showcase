using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class LlmConfigurationMap : IEntityTypeConfiguration<LlmConfiguration>
{
    public void Configure(EntityTypeBuilder<LlmConfiguration> builder)
    {
        builder.ToTable("LlmConfigurations");

        builder.HasKey(x => x.Id);

        // Note: LlmServerUrl removed - server URLs are managed via LlmServers table for load balancing

        builder.Property(x => x.ModelName)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(LlmDefaults.ModelName);

        builder.Property(x => x.VisionModelName)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(LlmDefaults.VisionModelName);

        builder.Property(x => x.VisionEnabled)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.VisionEnabled);

        builder.Property(x => x.EmbeddingModelName)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue(LlmDefaults.EmbeddingModelName);

        builder.Property(x => x.EmbeddingEnabled)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EmbeddingEnabled);

        builder.Property(x => x.EmbeddingDimension)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EmbeddingDimension);

        builder.Property(x => x.EmbeddingTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EmbeddingTimeoutSeconds);

        builder.Property(x => x.MaxTokens)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.MaxTokens);

        builder.Property(x => x.Temperature)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.Temperature);

        builder.Property(x => x.ContextWindowSize)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ContextWindowSize);

        builder.Property(x => x.NumPredict)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.NumPredict);

        // Nullable — when null, Python's TokenBudget derives this from
        // ContextWindowSize - NumPredict - prompt_overhead - safety_margin.
        // When set, validated by LlmConfigurationValidator on PUT.
        builder.Property(x => x.MaxContentTokens)
            .IsRequired(false);

        builder.Property(x => x.TimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.TimeoutSeconds);

        builder.Property(x => x.ConditionAnalysisTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ConditionAnalysisTimeoutSeconds);

        builder.Property(x => x.MarketPredictionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.MarketPredictionTimeoutSeconds);

        builder.Property(x => x.MarketContextTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.MarketContextTimeoutSeconds);

        builder.Property(x => x.NegotiationStrategyTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.NegotiationStrategyTimeoutSeconds);

        builder.Property(x => x.AuthenticityCheckTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.AuthenticityCheckTimeoutSeconds);

        builder.Property(x => x.NaturalLanguageSearchTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.NaturalLanguageSearchTimeoutSeconds);

        builder.Property(x => x.DataExtractionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.DataExtractionTimeoutSeconds);

        builder.Property(x => x.SailboatDataExtractionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SailboatDataExtractionTimeoutSeconds);

        builder.Property(x => x.EnrichmentTotalTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EnrichmentTotalTimeoutSeconds);

        builder.Property(x => x.BoatResearchTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.BoatResearchTimeoutSeconds);

        builder.Property(x => x.TextGenerationTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.TextGenerationTimeoutSeconds);

        builder.Property(x => x.SemanticRecommendationsTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SemanticRecommendationsTimeoutSeconds);

        builder.Property(x => x.SemanticSearchTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SemanticSearchTimeoutSeconds);

        builder.Property(x => x.SemanticInvestmentAnalysisTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SemanticInvestmentAnalysisTimeoutSeconds);

        builder.Property(x => x.SemanticTrackingTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SemanticTrackingTimeoutSeconds);

        builder.Property(x => x.TopK)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.TopK);

        builder.Property(x => x.TopP)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.TopP);

        builder.Property(x => x.IsEnabled)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.IsEnabled);

        builder.Property(x => x.AutoDownloadModels)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.AutoDownloadModels);

        builder.Property(x => x.EnableCloudFallback)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EnableCloudFallback);

        builder.Property(x => x.EnableCostTracking)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EnableCostTracking);

        builder.Property(x => x.ServerSelectionStrategy)
            .HasConversion<string>()
            .HasMaxLength(50)
            .HasDefaultValue(LlmDefaults.ServerSelectionStrategy);

        // LLM-guided URL ranking (drives the crawl frontier priority queue)
        builder.Property(x => x.EnableLlmUrlRanking)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EnableLlmUrlRanking);

        builder.Property(x => x.MaxLlmUrlRankingCallsPerRun)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.MaxLlmUrlRankingCallsPerRun);

        builder.Property(x => x.MaxLlmUrlRankingCallsPerDomain)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.MaxLlmUrlRankingCallsPerDomain);

        builder.Property(x => x.LlmUrlRankingBatchSize)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.LlmUrlRankingBatchSize);

        // URL pattern learning cache thresholds
        builder.Property(x => x.UrlPatternCacheMinConfidence)
            .IsRequired()
            .HasPrecision(8, 4)
            .HasDefaultValue(LlmDefaults.UrlPatternCacheMinConfidence);

        builder.Property(x => x.UrlPatternCacheMinSupport)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.UrlPatternCacheMinSupport);

        builder.Property(x => x.UrlPatternStalenessDays)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.UrlPatternStalenessDays);

        builder.Property(x => x.EnableUrlEmbeddingFastPath)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.EnableUrlEmbeddingFastPath);

        // Extraction behavior settings
        builder.Property(x => x.ExtractionMaxRetries)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionMaxRetries);

        builder.Property(x => x.ExtractionRetryDelaySeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionRetryDelaySeconds);

        builder.Property(x => x.ExtractionCircuitBreakerFailureThreshold)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionCircuitBreakerFailureThreshold);

        builder.Property(x => x.ExtractionCircuitBreakerRecoverySeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionCircuitBreakerRecoverySeconds);

        builder.Property(x => x.ExtractionCircuitBreakerSuccessThreshold)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionCircuitBreakerSuccessThreshold);

        builder.Property(x => x.ExtractionPatternCacheTtlSeconds)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionPatternCacheTtlSeconds);

        builder.Property(x => x.ExtractionPatternCacheMaxEntries)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionPatternCacheMaxEntries);

        builder.Property(x => x.ExtractionPatternMinSimilarity)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionPatternMinSimilarity);

        builder.Property(x => x.ExtractionBaseConfidence)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.ExtractionBaseConfidence);

        builder.Property(x => x.SailboatDataQualityThreshold)
            .IsRequired()
            .HasDefaultValue(LlmDefaults.SailboatDataQualityThreshold);

        builder.Property(x => x.SimilarityFallbackMultiplier)
            .IsRequired()
            .HasPrecision(5, 4)
            .HasDefaultValue(LlmDefaults.SimilarityFallbackMultiplier);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        // Default provider relationship
        builder.HasOne(x => x.DefaultProvider)
            .WithMany()
            .HasForeignKey(x => x.DefaultProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        // Per-operation-type provider relationships
        // Use Restrict (NO ACTION) to avoid SQL Server multiple cascade paths error
        // (DefaultProviderId already uses SetNull on the same target table)
        builder.HasOne(x => x.TextProvider)
            .WithMany()
            .HasForeignKey(x => x.TextProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.EmbeddingProvider)
            .WithMany()
            .HasForeignKey(x => x.EmbeddingProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.VisionProvider)
            .WithMany()
            .HasForeignKey(x => x.VisionProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(x => x.DefaultProviderId)
            .HasDatabaseName("IX_LlmConfigurations_DefaultProviderId");

        builder.HasIndex(x => x.TextProviderId)
            .HasDatabaseName("IX_LlmConfigurations_TextProviderId");

        builder.HasIndex(x => x.EmbeddingProviderId)
            .HasDatabaseName("IX_LlmConfigurations_EmbeddingProviderId");

        builder.HasIndex(x => x.VisionProviderId)
            .HasDatabaseName("IX_LlmConfigurations_VisionProviderId");
    }
}
