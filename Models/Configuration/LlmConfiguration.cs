using SailNexus.Constants;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration settings for LLM operations.
/// Supports both local LLM servers and cloud providers (OpenAI, Anthropic, etc.)
/// These settings are stored in the database and can be configured from the frontend.
/// All default values reference <see cref="LlmDefaults"/> — the single source of truth.
/// </summary>
public class LlmConfiguration
{
    public int Id { get; set; }

    /// <summary>
    /// The default provider to use for LLM operations.
    /// If null, uses the first enabled provider with IsDefault=true or lowest priority.
    /// </summary>
    public int? DefaultProviderId { get; set; }

    /// <summary>
    /// The model name to use for text generation with local providers.
    /// For cloud providers, the model is specified in LlmProviderModel or per-request.
    /// Server selection is handled by the LlmServers load balancer.
    /// </summary>
    public string ModelName { get; set; } = LlmDefaults.ModelName;

    /// <summary>
    /// The vision model name for image analysis.
    /// </summary>
    public string VisionModelName { get; set; } = LlmDefaults.VisionModelName;

    /// <summary>
    /// Whether vision/image analysis is enabled
    /// </summary>
    public bool VisionEnabled { get; set; } = LlmDefaults.VisionEnabled;

    /// <summary>
    /// The embedding model name for semantic search.
    /// </summary>
    public string EmbeddingModelName { get; set; } = LlmDefaults.EmbeddingModelName;

    /// <summary>
    /// Whether embedding generation is enabled
    /// </summary>
    public bool EmbeddingEnabled { get; set; } = LlmDefaults.EmbeddingEnabled;

    /// <summary>
    /// The embedding dimension size (depends on the model, e.g., 768 for nomic-embed-text)
    /// </summary>
    public int EmbeddingDimension { get; set; } = LlmDefaults.EmbeddingDimension;

    /// <summary>
    /// Timeout in seconds for embedding requests (longer than normal to allow model loading)
    /// </summary>
    public int EmbeddingTimeoutSeconds { get; set; } = LlmDefaults.EmbeddingTimeoutSeconds;

    /// <summary>
    /// Maximum number of tokens to generate in a response.
    /// </summary>
    public int MaxTokens { get; set; } = LlmDefaults.MaxTokens;

    /// <summary>
    /// Temperature setting for response randomness (0.0 = deterministic, 1.0 = creative)
    /// </summary>
    public float Temperature { get; set; } = LlmDefaults.Temperature;

    /// <summary>
    /// Context window size in tokens (how much context the model can consider).
    /// Total context budget (input + output) in tokens.
    /// 32768 uses ~2-3.2GB KV cache + ~3.2GB model weights = ~6-7GB on a 10GB GPU.
    /// </summary>
    public int ContextWindowSize { get; set; } = LlmDefaults.ContextWindowSize;

    /// <summary>
    /// Maximum tokens to predict/generate.
    /// Caps the output portion of the context window.
    /// </summary>
    public int NumPredict { get; set; } = LlmDefaults.NumPredict;

    /// <summary>
    /// Optional override for the max content tokens budget.
    /// When null (the default), the Python TokenBudget module derives this as
    /// `ContextWindowSize - NumPredict - prompt_overhead - safety_margin`.
    /// When set, the value is validated by <see cref="Services.Configuration.LlmConfigurationValidator"/>
    /// to ensure `override + NumPredict + prompt_overhead + safety_margin <= ContextWindowSize`.
    /// Never silently clamped — invalid overrides return 400 on PUT.
    /// </summary>
    public int? MaxContentTokens { get; set; }

    /// <summary>
    /// Default request timeout in seconds for general LLM operations
    /// </summary>
    public int TimeoutSeconds { get; set; } = LlmDefaults.TimeoutSeconds;

    /// <summary>
    /// Timeout for condition analysis requests (image analysis, description parsing)
    /// </summary>
    public int ConditionAnalysisTimeoutSeconds { get; set; } = LlmDefaults.ConditionAnalysisTimeoutSeconds;

    /// <summary>
    /// Timeout for market prediction requests
    /// </summary>
    public int MarketPredictionTimeoutSeconds { get; set; } = LlmDefaults.MarketPredictionTimeoutSeconds;

    /// <summary>
    /// Timeout for the market-context narrative endpoint. Shorter than the
    /// per-boat market prediction because it runs on every recommendation
    /// request and should stay snappy.
    /// </summary>
    public int MarketContextTimeoutSeconds { get; set; } = LlmDefaults.MarketContextTimeoutSeconds;

    /// <summary>
    /// Timeout for negotiation strategy generation
    /// </summary>
    public int NegotiationStrategyTimeoutSeconds { get; set; } = LlmDefaults.NegotiationStrategyTimeoutSeconds;

    /// <summary>
    /// Timeout for listing authenticity verification
    /// </summary>
    public int AuthenticityCheckTimeoutSeconds { get; set; } = LlmDefaults.AuthenticityCheckTimeoutSeconds;

    /// <summary>
    /// Timeout for natural language search processing
    /// </summary>
    public int NaturalLanguageSearchTimeoutSeconds { get; set; } = LlmDefaults.NaturalLanguageSearchTimeoutSeconds;

    /// <summary>
    /// Timeout for data extraction operations
    /// </summary>
    public int DataExtractionTimeoutSeconds { get; set; } = LlmDefaults.DataExtractionTimeoutSeconds;

    /// <summary>
    /// Timeout for SailboatData.com LLM extraction per boat.
    /// LLM extraction can take 2-5 minutes for complex pages with many specs.
    /// This is per-boat, not total - use EnrichmentTotalTimeoutSeconds for overall limit.
    /// </summary>
    public int SailboatDataExtractionTimeoutSeconds { get; set; } = LlmDefaults.SailboatDataExtractionTimeoutSeconds;

    /// <summary>
    /// Total timeout for enrichment process when processing multiple boats.
    /// This covers searching, fetching, and LLM extraction for ALL discovered boats.
    /// </summary>
    public int EnrichmentTotalTimeoutSeconds { get; set; } = LlmDefaults.EnrichmentTotalTimeoutSeconds;

    /// <summary>
    /// Timeout for boat research with tool-calling (longer due to multiple searches)
    /// </summary>
    public int BoatResearchTimeoutSeconds { get; set; } = LlmDefaults.BoatResearchTimeoutSeconds;

    /// <summary>
    /// Timeout for text generation requests
    /// </summary>
    public int TextGenerationTimeoutSeconds { get; set; } = LlmDefaults.TextGenerationTimeoutSeconds;

    /// <summary>
    /// Timeout for semantic recommendation requests
    /// </summary>
    public int SemanticRecommendationsTimeoutSeconds { get; set; } = LlmDefaults.SemanticRecommendationsTimeoutSeconds;

    /// <summary>
    /// Timeout for semantic search requests
    /// </summary>
    public int SemanticSearchTimeoutSeconds { get; set; } = LlmDefaults.SemanticSearchTimeoutSeconds;

    /// <summary>
    /// Timeout for semantic investment analysis requests
    /// </summary>
    public int SemanticInvestmentAnalysisTimeoutSeconds { get; set; } = LlmDefaults.SemanticInvestmentAnalysisTimeoutSeconds;

    /// <summary>
    /// Timeout for semantic interaction tracking (shorter as non-critical)
    /// </summary>
    public int SemanticTrackingTimeoutSeconds { get; set; } = LlmDefaults.SemanticTrackingTimeoutSeconds;

    /// <summary>
    /// Top-K sampling parameter
    /// </summary>
    public int TopK { get; set; } = LlmDefaults.TopK;

    /// <summary>
    /// Top-P (nucleus) sampling parameter
    /// </summary>
    public float TopP { get; set; } = LlmDefaults.TopP;

    /// <summary>
    /// Whether the LLM service is enabled
    /// </summary>
    public bool IsEnabled { get; set; } = LlmDefaults.IsEnabled;

    /// <summary>
    /// Whether to automatically download missing models (for local providers)
    /// </summary>
    public bool AutoDownloadModels { get; set; } = LlmDefaults.AutoDownloadModels;

    /// <summary>
    /// Whether to enable cloud provider fallback when local providers fail
    /// </summary>
    public bool EnableCloudFallback { get; set; } = LlmDefaults.EnableCloudFallback;

    /// <summary>
    /// Whether to track and record LLM usage costs
    /// </summary>
    public bool EnableCostTracking { get; set; } = LlmDefaults.EnableCostTracking;

    /// <summary>
    /// Strategy for selecting LLM servers from the routing chain.
    /// PriorityFailover = strict priority order (default), RoundRobin = rotate, etc.
    /// </summary>
    public LlmServerSelectionStrategy ServerSelectionStrategy { get; set; } = LlmDefaults.ServerSelectionStrategy;

    /// <summary>
    /// Enable LLM-guided URL ranking during crawl discovery.
    /// The scoring LLM drives the crawl frontier's priority queue — URLs with the
    /// highest expected value are fetched first. Regex patterns cannot work for every
    /// site, so this is the default mechanism for intelligent URL categorization.
    /// </summary>
    public bool EnableLlmUrlRanking { get; set; } = LlmDefaults.EnableLlmUrlRanking;

    /// <summary>
    /// Maximum LLM URL-ranking calls per discovery run (global budget shared across all domains).
    /// </summary>
    public int MaxLlmUrlRankingCallsPerRun { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerRun;

    /// <summary>
    /// Per-domain cap on LLM URL-ranking calls. Prevents a single dominant domain
    /// from starving later seeds in multi-seed runs.
    /// </summary>
    public int MaxLlmUrlRankingCallsPerDomain { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerDomain;

    /// <summary>
    /// Batch size for LLM URL ranking (URLs per LLM call).
    /// </summary>
    public int LlmUrlRankingBatchSize { get; set; } = LlmDefaults.LlmUrlRankingBatchSize;

    /// <summary>
    /// Minimum Wilson confidence required for tier-1 pattern cache lookups to short-circuit
    /// the LLM scoring tier. Lower values trust weaker evidence.
    /// </summary>
    public double UrlPatternCacheMinConfidence { get; set; } = LlmDefaults.UrlPatternCacheMinConfidence;

    /// <summary>
    /// Minimum support count (distinct URLs observed under a template) required for
    /// tier-1 pattern cache lookups.
    /// </summary>
    public int UrlPatternCacheMinSupport { get; set; } = LlmDefaults.UrlPatternCacheMinSupport;

    /// <summary>
    /// Days after which a URL classification pattern is considered stale and re-validated
    /// by the LLM tier instead of trusted from cache.
    /// </summary>
    public int UrlPatternStalenessDays { get; set; } = LlmDefaults.UrlPatternStalenessDays;

    /// <summary>
    /// Whether the embedding-based tier-1 fast path is enabled for URL classification.
    /// Off by default; flip on after telemetry proves the hit rate is worth the extra cost.
    /// </summary>
    public bool EnableUrlEmbeddingFastPath { get; set; } = LlmDefaults.EnableUrlEmbeddingFastPath;

    // Extraction behavior settings (configurable from admin UI)

    /// <summary>
    /// Maximum retry attempts for LLM extraction calls
    /// </summary>
    public int ExtractionMaxRetries { get; set; } = LlmDefaults.ExtractionMaxRetries;

    /// <summary>
    /// Delay in seconds between extraction retries
    /// </summary>
    public int ExtractionRetryDelaySeconds { get; set; } = LlmDefaults.ExtractionRetryDelaySeconds;

    /// <summary>
    /// Number of consecutive failures before circuit breaker opens
    /// </summary>
    public int ExtractionCircuitBreakerFailureThreshold { get; set; } = LlmDefaults.ExtractionCircuitBreakerFailureThreshold;

    /// <summary>
    /// Seconds to wait before attempting recovery after circuit breaker opens
    /// </summary>
    public int ExtractionCircuitBreakerRecoverySeconds { get; set; } = LlmDefaults.ExtractionCircuitBreakerRecoverySeconds;

    /// <summary>
    /// Number of consecutive successes needed to close circuit breaker
    /// </summary>
    public int ExtractionCircuitBreakerSuccessThreshold { get; set; } = LlmDefaults.ExtractionCircuitBreakerSuccessThreshold;

    /// <summary>
    /// TTL in seconds for cached extraction patterns
    /// </summary>
    public int ExtractionPatternCacheTtlSeconds { get; set; } = LlmDefaults.ExtractionPatternCacheTtlSeconds;

    /// <summary>
    /// Maximum number of entries in the extraction pattern cache
    /// </summary>
    public int ExtractionPatternCacheMaxEntries { get; set; } = LlmDefaults.ExtractionPatternCacheMaxEntries;

    /// <summary>
    /// Minimum similarity score for extraction pattern matching (0.0-1.0)
    /// </summary>
    public float ExtractionPatternMinSimilarity { get; set; } = LlmDefaults.ExtractionPatternMinSimilarity;

    /// <summary>
    /// Multiplier applied to the minimum similarity threshold when a vector search
    /// returns no results and a relaxed retry is attempted. The retry uses
    /// `min_similarity * SimilarityFallbackMultiplier` as the threshold.
    /// Must be in (0.0, 1.0]. Default 0.9 (retry at 90% of the primary threshold).
    /// </summary>
    public double SimilarityFallbackMultiplier { get; set; } = LlmDefaults.SimilarityFallbackMultiplier;

    /// <summary>
    /// Base confidence score for LLM extraction results (0.0-1.0)
    /// </summary>
    public float ExtractionBaseConfidence { get; set; } = LlmDefaults.ExtractionBaseConfidence;

    /// <summary>
    /// Quality threshold for SailboatData LLM extraction (0.0-1.0)
    /// </summary>
    public float SailboatDataQualityThreshold { get; set; } = LlmDefaults.SailboatDataQualityThreshold;

    /// <summary>
    /// Per-operation-type provider routing: which provider handles Text operations.
    /// If null, uses legacy routing (local-first or default provider).
    /// </summary>
    public int? TextProviderId { get; set; }

    /// <summary>
    /// Per-operation-type provider routing: which provider handles Embedding operations.
    /// If null, uses legacy routing (local-first or default provider).
    /// </summary>
    public int? EmbeddingProviderId { get; set; }

    /// <summary>
    /// Per-operation-type provider routing: which provider handles Vision operations.
    /// If null, uses legacy routing (local-first or default provider).
    /// </summary>
    public int? VisionProviderId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual LlmProvider? DefaultProvider { get; set; }
    public virtual LlmProvider? TextProvider { get; set; }
    public virtual LlmProvider? EmbeddingProvider { get; set; }
    public virtual LlmProvider? VisionProvider { get; set; }
}
