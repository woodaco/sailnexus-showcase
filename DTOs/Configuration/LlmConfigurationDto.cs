using SailNexus.Constants;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for LLM configuration settings.
/// Server URLs are managed via LlmServers for load balancing.
/// All defaults reference <see cref="LlmDefaults"/>.
/// </summary>
public class LlmConfigurationDto
{
    public int Id { get; set; }
    public string ModelName { get; set; } = LlmDefaults.ModelName;

    // Vision model settings
    public string VisionModelName { get; set; } = LlmDefaults.VisionModelName;
    public bool VisionEnabled { get; set; } = LlmDefaults.VisionEnabled;

    // Embedding model settings
    public string EmbeddingModelName { get; set; } = LlmDefaults.EmbeddingModelName;
    public bool EmbeddingEnabled { get; set; } = LlmDefaults.EmbeddingEnabled;
    public int EmbeddingDimension { get; set; } = LlmDefaults.EmbeddingDimension;
    public int EmbeddingTimeoutSeconds { get; set; } = LlmDefaults.EmbeddingTimeoutSeconds;

    public int MaxTokens { get; set; } = LlmDefaults.MaxTokens;
    public float Temperature { get; set; } = LlmDefaults.Temperature;
    public int ContextWindowSize { get; set; } = LlmDefaults.ContextWindowSize;
    public int NumPredict { get; set; } = LlmDefaults.NumPredict;

    /// <summary>
    /// Optional override for max content tokens. When null, the Python TokenBudget module
    /// derives it from ContextWindowSize - NumPredict - prompt_overhead - safety_margin.
    /// </summary>
    public int? MaxContentTokens { get; set; }

    // Timeout settings (all configurable from admin UI)
    public int TimeoutSeconds { get; set; } = LlmDefaults.TimeoutSeconds;
    public int ConditionAnalysisTimeoutSeconds { get; set; } = LlmDefaults.ConditionAnalysisTimeoutSeconds;
    public int MarketPredictionTimeoutSeconds { get; set; } = LlmDefaults.MarketPredictionTimeoutSeconds;
    public int MarketContextTimeoutSeconds { get; set; } = LlmDefaults.MarketContextTimeoutSeconds;
    public int NegotiationStrategyTimeoutSeconds { get; set; } = LlmDefaults.NegotiationStrategyTimeoutSeconds;
    public int AuthenticityCheckTimeoutSeconds { get; set; } = LlmDefaults.AuthenticityCheckTimeoutSeconds;
    public int NaturalLanguageSearchTimeoutSeconds { get; set; } = LlmDefaults.NaturalLanguageSearchTimeoutSeconds;
    public int DataExtractionTimeoutSeconds { get; set; } = LlmDefaults.DataExtractionTimeoutSeconds;
    public int SailboatDataExtractionTimeoutSeconds { get; set; } = LlmDefaults.SailboatDataExtractionTimeoutSeconds;
    public int EnrichmentTotalTimeoutSeconds { get; set; } = LlmDefaults.EnrichmentTotalTimeoutSeconds;
    public int BoatResearchTimeoutSeconds { get; set; } = LlmDefaults.BoatResearchTimeoutSeconds;
    public int TextGenerationTimeoutSeconds { get; set; } = LlmDefaults.TextGenerationTimeoutSeconds;
    public int SemanticRecommendationsTimeoutSeconds { get; set; } = LlmDefaults.SemanticRecommendationsTimeoutSeconds;
    public int SemanticSearchTimeoutSeconds { get; set; } = LlmDefaults.SemanticSearchTimeoutSeconds;
    public int SemanticInvestmentAnalysisTimeoutSeconds { get; set; } = LlmDefaults.SemanticInvestmentAnalysisTimeoutSeconds;
    public int SemanticTrackingTimeoutSeconds { get; set; } = LlmDefaults.SemanticTrackingTimeoutSeconds;

    public int TopK { get; set; } = LlmDefaults.TopK;
    public float TopP { get; set; } = LlmDefaults.TopP;
    public bool IsEnabled { get; set; } = LlmDefaults.IsEnabled;
    public bool AutoDownloadModels { get; set; } = LlmDefaults.AutoDownloadModels;

    // Provider settings (for cloud provider support)
    public int? DefaultProviderId { get; set; }
    public int? TextProviderId { get; set; }
    public int? EmbeddingProviderId { get; set; }
    public int? VisionProviderId { get; set; }
    public bool EnableCloudFallback { get; set; } = LlmDefaults.EnableCloudFallback;
    public bool EnableCostTracking { get; set; } = LlmDefaults.EnableCostTracking;
    public string ServerSelectionStrategy { get; set; } = LlmDefaults.ServerSelectionStrategy.ToString();

    // LLM-guided URL ranking - drives the crawl frontier priority queue
    public bool EnableLlmUrlRanking { get; set; } = LlmDefaults.EnableLlmUrlRanking;
    public int MaxLlmUrlRankingCallsPerRun { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerRun;
    public int MaxLlmUrlRankingCallsPerDomain { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerDomain;
    public int LlmUrlRankingBatchSize { get; set; } = LlmDefaults.LlmUrlRankingBatchSize;

    // URL pattern learning cache thresholds
    public double UrlPatternCacheMinConfidence { get; set; } = LlmDefaults.UrlPatternCacheMinConfidence;
    public int UrlPatternCacheMinSupport { get; set; } = LlmDefaults.UrlPatternCacheMinSupport;
    public int UrlPatternStalenessDays { get; set; } = LlmDefaults.UrlPatternStalenessDays;
    public bool EnableUrlEmbeddingFastPath { get; set; } = LlmDefaults.EnableUrlEmbeddingFastPath;

    // Extraction behavior settings
    public int ExtractionMaxRetries { get; set; } = LlmDefaults.ExtractionMaxRetries;
    public int ExtractionRetryDelaySeconds { get; set; } = LlmDefaults.ExtractionRetryDelaySeconds;
    public int ExtractionCircuitBreakerFailureThreshold { get; set; } = LlmDefaults.ExtractionCircuitBreakerFailureThreshold;
    public int ExtractionCircuitBreakerRecoverySeconds { get; set; } = LlmDefaults.ExtractionCircuitBreakerRecoverySeconds;
    public int ExtractionCircuitBreakerSuccessThreshold { get; set; } = LlmDefaults.ExtractionCircuitBreakerSuccessThreshold;
    public int ExtractionPatternCacheTtlSeconds { get; set; } = LlmDefaults.ExtractionPatternCacheTtlSeconds;
    public int ExtractionPatternCacheMaxEntries { get; set; } = LlmDefaults.ExtractionPatternCacheMaxEntries;
    public float ExtractionPatternMinSimilarity { get; set; } = LlmDefaults.ExtractionPatternMinSimilarity;
    public float ExtractionBaseConfidence { get; set; } = LlmDefaults.ExtractionBaseConfidence;
    public float SailboatDataQualityThreshold { get; set; } = LlmDefaults.SailboatDataQualityThreshold;
    public double SimilarityFallbackMultiplier { get; set; } = LlmDefaults.SimilarityFallbackMultiplier;

    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Request DTO for updating LLM configuration.
/// Server URLs are managed via LlmServers for load balancing.
/// </summary>
public class UpdateLlmConfigurationRequest
{
    // Vision model settings
    public bool? VisionEnabled { get; set; }

    // Embedding model settings
    public bool? EmbeddingEnabled { get; set; }
    public int? EmbeddingDimension { get; set; }
    public int? EmbeddingTimeoutSeconds { get; set; }

    public int? MaxTokens { get; set; }
    public float? Temperature { get; set; }
    public int? ContextWindowSize { get; set; }
    public int? NumPredict { get; set; }
    public int? MaxContentTokens { get; set; }

    // Timeout settings
    public int? TimeoutSeconds { get; set; }
    public int? ConditionAnalysisTimeoutSeconds { get; set; }
    public int? MarketPredictionTimeoutSeconds { get; set; }
    public int? MarketContextTimeoutSeconds { get; set; }
    public int? NegotiationStrategyTimeoutSeconds { get; set; }
    public int? AuthenticityCheckTimeoutSeconds { get; set; }
    public int? NaturalLanguageSearchTimeoutSeconds { get; set; }
    public int? DataExtractionTimeoutSeconds { get; set; }
    public int? SailboatDataExtractionTimeoutSeconds { get; set; }
    public int? EnrichmentTotalTimeoutSeconds { get; set; }
    public int? BoatResearchTimeoutSeconds { get; set; }
    public int? TextGenerationTimeoutSeconds { get; set; }
    public int? SemanticRecommendationsTimeoutSeconds { get; set; }
    public int? SemanticSearchTimeoutSeconds { get; set; }
    public int? SemanticInvestmentAnalysisTimeoutSeconds { get; set; }
    public int? SemanticTrackingTimeoutSeconds { get; set; }

    public int? TopK { get; set; }
    public float? TopP { get; set; }
    public bool? IsEnabled { get; set; }
    public bool? AutoDownloadModels { get; set; }

    // Provider settings
    public int? DefaultProviderId { get; set; }
    public int? TextProviderId { get; set; }
    public int? EmbeddingProviderId { get; set; }
    public int? VisionProviderId { get; set; }
    public bool? EnableCloudFallback { get; set; }
    public bool? EnableCostTracking { get; set; }
    public string? ServerSelectionStrategy { get; set; }

    // LLM-guided URL ranking
    public bool? EnableLlmUrlRanking { get; set; }
    public int? MaxLlmUrlRankingCallsPerRun { get; set; }
    public int? MaxLlmUrlRankingCallsPerDomain { get; set; }
    public int? LlmUrlRankingBatchSize { get; set; }

    // URL pattern learning cache thresholds
    public double? UrlPatternCacheMinConfidence { get; set; }
    public int? UrlPatternCacheMinSupport { get; set; }
    public int? UrlPatternStalenessDays { get; set; }
    public bool? EnableUrlEmbeddingFastPath { get; set; }

    // Extraction behavior settings
    public int? ExtractionMaxRetries { get; set; }
    public int? ExtractionRetryDelaySeconds { get; set; }
    public int? ExtractionCircuitBreakerFailureThreshold { get; set; }
    public int? ExtractionCircuitBreakerRecoverySeconds { get; set; }
    public int? ExtractionCircuitBreakerSuccessThreshold { get; set; }
    public int? ExtractionPatternCacheTtlSeconds { get; set; }
    public int? ExtractionPatternCacheMaxEntries { get; set; }
    public float? ExtractionPatternMinSimilarity { get; set; }
    public float? ExtractionBaseConfidence { get; set; }
    public float? SailboatDataQualityThreshold { get; set; }
    public double? SimilarityFallbackMultiplier { get; set; }
}
