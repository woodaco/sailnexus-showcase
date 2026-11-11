using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for all LLM configuration default values.
/// Every model initializer, entity map HasDefaultValue, seeder, and controller fallback
/// MUST reference constants from this class instead of hardcoding literals.
/// </summary>
public static class LlmDefaults
{
    // ── Models ──────────────────────────────────────────────────────────────
    // The canonical/global model name is the llama-server GGUF filename form —
    // that's what the local (highest-priority) server serves. An Ollama server
    // serves the same weights under Ollama's tag format ("qwen3.5:9b"), which
    // the per-server ModelTag takes care of on that row. (The BFG Ollama
    // fallback row is retired; bfg now runs llama-swap behind the fleet gate.)
    public const string ModelName = "Qwen3.5-9B-Q4_K_M";
    public const string VisionModelName = "Qwen3.5-9B-Q4_K_M";
    public const string EmbeddingModelName = "nomic-embed-text:latest";
    public const int EmbeddingDimension = 768;

    /// <summary>Ollama tag for the same qwen3.5-9b weights on an Ollama server.</summary>
    public const string OllamaModelTag = "qwen3.5:9b";

    // ── Models (LM Studio format — org/model style IDs) ─────────────────────
    public const string LmStudioModelName = "qwen/qwen3.5-9b";
    public const string LmStudioVisionModelName = "qwen/qwen3.5-9b";
    public const string LmStudioEmbeddingModelName = "text-embedding-nomic-embed-text-v1.5";

    // ── URLs ─────────────────────────────────────────────────────────────────
    public const string LocalLlmUrl = "http://localhost:8080";

    // ── Token / context settings ─────────────────────────────────────────────
    // MaxContentTokens is intentionally absent — it is now a nullable column on
    // LlmConfiguration, derived at runtime by the Python TokenBudget module as
    // `ContextWindowSize - NumPredict - prompt_overhead - safety_margin`.
    // Admins may still set an override via the admin UI, but the validator enforces
    // that any override respects the equation above. See
    // scraper_service/transport/token_budget.py.
    public const int MaxTokens = 32768;
    public const int ContextWindowSize = 131072;
    public const int NumPredict = 8192;

    // ── Per-server concurrency ──────────────────────────────────────────────
    /// <summary>
    /// Default concurrent request cap per LLM server. Set to 1 because stock
    /// llama-server and Ollama both expose a single parallel inference slot.
    /// Admins running multi-slot deployments raise the per-row value in the
    /// admin UI (LlmServers table). This is the only concurrency knob —
    /// the old global MaxConcurrentLlmRequests is deleted.
    /// </summary>
    // 3 is the production-safe floor for a single-model server: Ollama +
    // llama-server both queue internally, so 3 in-flight requests interleave
    // without OOM. A value of 1 made the server a single point of contention
    // — one long generate_text pinned the slot for every other caller.
    public const int MaxConcurrentRequestsPerServer = 3;

    // ── Sampling ─────────────────────────────────────────────────────────────
    public const float Temperature = 0.0f;
    public const int TopK = 10;
    public const float TopP = 0.9f;

    // ── Timeouts (seconds) ───────────────────────────────────────────────────
    public const int EmbeddingTimeoutSeconds = 120;
    public const int TimeoutSeconds = 600;
    public const int ConditionAnalysisTimeoutSeconds = 300;
    public const int MarketPredictionTimeoutSeconds = 300;
    public const int MarketContextTimeoutSeconds = 45;
    public const int NegotiationStrategyTimeoutSeconds = 300;
    public const int AuthenticityCheckTimeoutSeconds = 300;
    public const int NaturalLanguageSearchTimeoutSeconds = 300;
    public const int DataExtractionTimeoutSeconds = 900;
    public const int SailboatDataExtractionTimeoutSeconds = 900;
    public const int EnrichmentTotalTimeoutSeconds = 900;
    public const int BoatResearchTimeoutSeconds = 600;
    public const int TextGenerationTimeoutSeconds = 300;
    public const int SemanticRecommendationsTimeoutSeconds = 300;
    public const int SemanticSearchTimeoutSeconds = 300;
    public const int SemanticInvestmentAnalysisTimeoutSeconds = 300;
    public const int SemanticTrackingTimeoutSeconds = 30;

    // ── Feature flags ────────────────────────────────────────────────────────
    public const bool VisionEnabled = true;
    public const bool EmbeddingEnabled = true;
    public const bool IsEnabled = true;
    public const bool AutoDownloadModels = true;
    public const bool EnableCloudFallback = false;
    public const bool EnableCostTracking = true;
    public const bool EnableLlmUrlRanking = true;
    public const int MaxLlmUrlRankingCallsPerRun = 20;
    public const int MaxLlmUrlRankingCallsPerDomain = 10;
    public const int LlmUrlRankingBatchSize = 25;

    // ── URL pattern learning cache (tier-1 lookup thresholds) ───────────────
    public const double UrlPatternCacheMinConfidence = 0.8;
    public const int UrlPatternCacheMinSupport = 5;
    public const int UrlPatternStalenessDays = 30;
    public const bool EnableUrlEmbeddingFastPath = false;

    // ── Extraction behavior ──────────────────────────────────────────────────
    public const int ExtractionMaxRetries = 2;
    public const int ExtractionRetryDelaySeconds = 1;
    public const int ExtractionCircuitBreakerFailureThreshold = 10;
    public const int ExtractionCircuitBreakerRecoverySeconds = 30;
    public const int ExtractionCircuitBreakerSuccessThreshold = 2;
    public const int ExtractionPatternCacheTtlSeconds = 3600;
    public const int ExtractionPatternCacheMaxEntries = 500;
    public const float ExtractionPatternMinSimilarity = 0.75f;
    public const float ExtractionBaseConfidence = 0.7f;
    public const float SailboatDataQualityThreshold = 0.5f;

    /// <summary>
    /// When a vector similarity query returns no results, the retry uses
    /// `min_similarity * SimilarityFallbackMultiplier` as its score threshold.
    /// Replaces the hardcoded `* 0.9` in scraper_service/services/vector_service.py.
    /// </summary>
    public const double SimilarityFallbackMultiplier = 0.9;

    // ── Server selection ─────────────────────────────────────────────────────
    public const LlmServerSelectionStrategy ServerSelectionStrategy =
        LlmServerSelectionStrategy.PriorityFailover;

    /// <summary>
    /// Creates a fully-populated <see cref="LlmConfiguration"/> entity with all defaults.
    /// Use this in seeders and managers instead of duplicating property assignments.
    /// </summary>
    public static LlmConfiguration CreateDefault() => new()
    {
        ModelName = LlmDefaults.ModelName,
        VisionModelName = LlmDefaults.VisionModelName,
        VisionEnabled = LlmDefaults.VisionEnabled,
        EmbeddingModelName = LlmDefaults.EmbeddingModelName,
        EmbeddingEnabled = LlmDefaults.EmbeddingEnabled,
        EmbeddingDimension = LlmDefaults.EmbeddingDimension,
        EmbeddingTimeoutSeconds = LlmDefaults.EmbeddingTimeoutSeconds,
        MaxTokens = LlmDefaults.MaxTokens,
        Temperature = LlmDefaults.Temperature,
        ContextWindowSize = LlmDefaults.ContextWindowSize,
        NumPredict = LlmDefaults.NumPredict,
        MaxContentTokens = null,  // derived at runtime by TokenBudget from context - output - overhead - margin
        TimeoutSeconds = LlmDefaults.TimeoutSeconds,
        ConditionAnalysisTimeoutSeconds = LlmDefaults.ConditionAnalysisTimeoutSeconds,
        MarketPredictionTimeoutSeconds = LlmDefaults.MarketPredictionTimeoutSeconds,
        MarketContextTimeoutSeconds = LlmDefaults.MarketContextTimeoutSeconds,
        NegotiationStrategyTimeoutSeconds = LlmDefaults.NegotiationStrategyTimeoutSeconds,
        AuthenticityCheckTimeoutSeconds = LlmDefaults.AuthenticityCheckTimeoutSeconds,
        NaturalLanguageSearchTimeoutSeconds = LlmDefaults.NaturalLanguageSearchTimeoutSeconds,
        DataExtractionTimeoutSeconds = LlmDefaults.DataExtractionTimeoutSeconds,
        SailboatDataExtractionTimeoutSeconds = LlmDefaults.SailboatDataExtractionTimeoutSeconds,
        EnrichmentTotalTimeoutSeconds = LlmDefaults.EnrichmentTotalTimeoutSeconds,
        BoatResearchTimeoutSeconds = LlmDefaults.BoatResearchTimeoutSeconds,
        TextGenerationTimeoutSeconds = LlmDefaults.TextGenerationTimeoutSeconds,
        SemanticRecommendationsTimeoutSeconds = LlmDefaults.SemanticRecommendationsTimeoutSeconds,
        SemanticSearchTimeoutSeconds = LlmDefaults.SemanticSearchTimeoutSeconds,
        SemanticInvestmentAnalysisTimeoutSeconds = LlmDefaults.SemanticInvestmentAnalysisTimeoutSeconds,
        SemanticTrackingTimeoutSeconds = LlmDefaults.SemanticTrackingTimeoutSeconds,
        TopK = LlmDefaults.TopK,
        TopP = LlmDefaults.TopP,
        IsEnabled = LlmDefaults.IsEnabled,
        AutoDownloadModels = LlmDefaults.AutoDownloadModels,
        EnableCloudFallback = LlmDefaults.EnableCloudFallback,
        EnableCostTracking = LlmDefaults.EnableCostTracking,
        ServerSelectionStrategy = LlmDefaults.ServerSelectionStrategy,
        EnableLlmUrlRanking = LlmDefaults.EnableLlmUrlRanking,
        MaxLlmUrlRankingCallsPerRun = LlmDefaults.MaxLlmUrlRankingCallsPerRun,
        MaxLlmUrlRankingCallsPerDomain = LlmDefaults.MaxLlmUrlRankingCallsPerDomain,
        LlmUrlRankingBatchSize = LlmDefaults.LlmUrlRankingBatchSize,
        UrlPatternCacheMinConfidence = LlmDefaults.UrlPatternCacheMinConfidence,
        UrlPatternCacheMinSupport = LlmDefaults.UrlPatternCacheMinSupport,
        UrlPatternStalenessDays = LlmDefaults.UrlPatternStalenessDays,
        EnableUrlEmbeddingFastPath = LlmDefaults.EnableUrlEmbeddingFastPath,
        ExtractionMaxRetries = LlmDefaults.ExtractionMaxRetries,
        ExtractionRetryDelaySeconds = LlmDefaults.ExtractionRetryDelaySeconds,
        ExtractionCircuitBreakerFailureThreshold = LlmDefaults.ExtractionCircuitBreakerFailureThreshold,
        ExtractionCircuitBreakerRecoverySeconds = LlmDefaults.ExtractionCircuitBreakerRecoverySeconds,
        ExtractionCircuitBreakerSuccessThreshold = LlmDefaults.ExtractionCircuitBreakerSuccessThreshold,
        ExtractionPatternCacheTtlSeconds = LlmDefaults.ExtractionPatternCacheTtlSeconds,
        ExtractionPatternCacheMaxEntries = LlmDefaults.ExtractionPatternCacheMaxEntries,
        ExtractionPatternMinSimilarity = LlmDefaults.ExtractionPatternMinSimilarity,
        ExtractionBaseConfidence = LlmDefaults.ExtractionBaseConfidence,
        SailboatDataQualityThreshold = LlmDefaults.SailboatDataQualityThreshold,
        SimilarityFallbackMultiplier = LlmDefaults.SimilarityFallbackMultiplier,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    /// <summary>
    /// Creates a fully-populated <see cref="LlmConfigurationDto"/> with all defaults.
    /// Use this in controllers as the Python-service fallback when the DB is unavailable.
    /// </summary>
    public static LlmConfigurationDto CreateDefaultDto() => new()
    {
        ModelName = LlmDefaults.ModelName,
        VisionModelName = LlmDefaults.VisionModelName,
        VisionEnabled = LlmDefaults.VisionEnabled,
        EmbeddingModelName = LlmDefaults.EmbeddingModelName,
        EmbeddingEnabled = LlmDefaults.EmbeddingEnabled,
        EmbeddingDimension = LlmDefaults.EmbeddingDimension,
        EmbeddingTimeoutSeconds = LlmDefaults.EmbeddingTimeoutSeconds,
        MaxTokens = LlmDefaults.MaxTokens,
        Temperature = LlmDefaults.Temperature,
        ContextWindowSize = LlmDefaults.ContextWindowSize,
        NumPredict = LlmDefaults.NumPredict,
        MaxContentTokens = null,  // derived at runtime by TokenBudget from context - output - overhead - margin
        TimeoutSeconds = LlmDefaults.TimeoutSeconds,
        ConditionAnalysisTimeoutSeconds = LlmDefaults.ConditionAnalysisTimeoutSeconds,
        MarketPredictionTimeoutSeconds = LlmDefaults.MarketPredictionTimeoutSeconds,
        MarketContextTimeoutSeconds = LlmDefaults.MarketContextTimeoutSeconds,
        NegotiationStrategyTimeoutSeconds = LlmDefaults.NegotiationStrategyTimeoutSeconds,
        AuthenticityCheckTimeoutSeconds = LlmDefaults.AuthenticityCheckTimeoutSeconds,
        NaturalLanguageSearchTimeoutSeconds = LlmDefaults.NaturalLanguageSearchTimeoutSeconds,
        DataExtractionTimeoutSeconds = LlmDefaults.DataExtractionTimeoutSeconds,
        SailboatDataExtractionTimeoutSeconds = LlmDefaults.SailboatDataExtractionTimeoutSeconds,
        EnrichmentTotalTimeoutSeconds = LlmDefaults.EnrichmentTotalTimeoutSeconds,
        BoatResearchTimeoutSeconds = LlmDefaults.BoatResearchTimeoutSeconds,
        TextGenerationTimeoutSeconds = LlmDefaults.TextGenerationTimeoutSeconds,
        SemanticRecommendationsTimeoutSeconds = LlmDefaults.SemanticRecommendationsTimeoutSeconds,
        SemanticSearchTimeoutSeconds = LlmDefaults.SemanticSearchTimeoutSeconds,
        SemanticInvestmentAnalysisTimeoutSeconds = LlmDefaults.SemanticInvestmentAnalysisTimeoutSeconds,
        SemanticTrackingTimeoutSeconds = LlmDefaults.SemanticTrackingTimeoutSeconds,
        TopK = LlmDefaults.TopK,
        TopP = LlmDefaults.TopP,
        IsEnabled = LlmDefaults.IsEnabled,
        AutoDownloadModels = LlmDefaults.AutoDownloadModels,
        EnableCloudFallback = LlmDefaults.EnableCloudFallback,
        EnableCostTracking = LlmDefaults.EnableCostTracking,
        ServerSelectionStrategy = LlmDefaults.ServerSelectionStrategy.ToString(),
        EnableLlmUrlRanking = LlmDefaults.EnableLlmUrlRanking,
        MaxLlmUrlRankingCallsPerRun = LlmDefaults.MaxLlmUrlRankingCallsPerRun,
        MaxLlmUrlRankingCallsPerDomain = LlmDefaults.MaxLlmUrlRankingCallsPerDomain,
        LlmUrlRankingBatchSize = LlmDefaults.LlmUrlRankingBatchSize,
        UrlPatternCacheMinConfidence = LlmDefaults.UrlPatternCacheMinConfidence,
        UrlPatternCacheMinSupport = LlmDefaults.UrlPatternCacheMinSupport,
        UrlPatternStalenessDays = LlmDefaults.UrlPatternStalenessDays,
        EnableUrlEmbeddingFastPath = LlmDefaults.EnableUrlEmbeddingFastPath,
        ExtractionMaxRetries = LlmDefaults.ExtractionMaxRetries,
        ExtractionRetryDelaySeconds = LlmDefaults.ExtractionRetryDelaySeconds,
        ExtractionCircuitBreakerFailureThreshold = LlmDefaults.ExtractionCircuitBreakerFailureThreshold,
        ExtractionCircuitBreakerRecoverySeconds = LlmDefaults.ExtractionCircuitBreakerRecoverySeconds,
        ExtractionCircuitBreakerSuccessThreshold = LlmDefaults.ExtractionCircuitBreakerSuccessThreshold,
        ExtractionPatternCacheTtlSeconds = LlmDefaults.ExtractionPatternCacheTtlSeconds,
        ExtractionPatternCacheMaxEntries = LlmDefaults.ExtractionPatternCacheMaxEntries,
        ExtractionPatternMinSimilarity = LlmDefaults.ExtractionPatternMinSimilarity,
        ExtractionBaseConfidence = LlmDefaults.ExtractionBaseConfidence,
        SailboatDataQualityThreshold = LlmDefaults.SailboatDataQualityThreshold,
        SimilarityFallbackMultiplier = LlmDefaults.SimilarityFallbackMultiplier,
    };
}
