using SailNexus.Constants;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO representing the complete system configuration export.
/// Contains all configurable settings that can be exported and imported.
/// Sensitive data (API keys, connection strings) are excluded for security.
/// </summary>
public class ConfigurationExportDto
{
    /// <summary>
    /// Export format version for compatibility checking during import.
    /// </summary>
    public string Version { get; set; } = "1.0";

    /// <summary>
    /// Timestamp when this export was created.
    /// </summary>
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Name of the source application that created this export.
    /// </summary>
    public string SourceApplication { get; set; } = "SailNexus";

    /// <summary>
    /// Environment from which this export was created (e.g., Development, Production).
    /// </summary>
    public string? SourceEnvironment { get; set; }

    /// <summary>
    /// System-wide settings including application name, timezone, and scheduling.
    /// </summary>
    public SystemSettingsExportDto? SystemSettings { get; set; }

    /// <summary>
    /// LLM configuration for AI/ML operations.
    /// </summary>
    public LlmConfigurationExportDto? LlmConfiguration { get; set; }

    /// <summary>
    /// Service URL configuration for external services.
    /// </summary>
    public ServiceUrlConfigurationExportDto? ServiceUrlConfiguration { get; set; }

    /// <summary>
    /// Scraper service configuration for web scraping operations.
    /// </summary>
    public ScraperServiceConfigurationExportDto? ScraperServiceConfiguration { get; set; }

    public ImageProcessingConfigurationExportDto? ImageProcessingConfiguration { get; set; }

    public QualityThresholdsConfigurationExportDto? QualityThresholdsConfiguration { get; set; }

    /// <summary>
    /// Resilience configuration for retry and circuit breaker policies.
    /// </summary>
    public ResilienceConfigurationExportDto? ResilienceConfiguration { get; set; }
}

/// <summary>
/// Exportable system settings (excludes internal IDs and timestamps).
/// </summary>
public class SystemSettingsExportDto
{
    public string ApplicationName { get; set; } = "SailNexus";
    public string Environment { get; set; } = "Development";
    public string Timezone { get; set; } = "UTC";
    public int MaxConcurrentScrapers { get; set; } = 3;
    public int DefaultTimeout { get; set; } = 30;
    public int RetryAttempts { get; set; } = 3;
    public bool EnableLogging { get; set; } = true;
    public string LogLevel { get; set; } = "Information";
    public string LoadBalancingStrategy { get; set; } = "RoundRobin";
    public int MinDelayBetweenScrapersSeconds { get; set; } = 30;
}

/// <summary>
/// Exportable LLM configuration (excludes provider-specific secrets).
/// </summary>
public class LlmConfigurationExportDto
{
    public string ModelName { get; set; } = LlmDefaults.ModelName;
    public string VisionModelName { get; set; } = LlmDefaults.VisionModelName;
    public bool VisionEnabled { get; set; } = LlmDefaults.VisionEnabled;
    public string EmbeddingModelName { get; set; } = LlmDefaults.EmbeddingModelName;
    public bool EmbeddingEnabled { get; set; } = LlmDefaults.EmbeddingEnabled;
    public int EmbeddingDimension { get; set; } = LlmDefaults.EmbeddingDimension;
    public int EmbeddingTimeoutSeconds { get; set; } = LlmDefaults.EmbeddingTimeoutSeconds;
    public int MaxTokens { get; set; } = LlmDefaults.MaxTokens;
    public float Temperature { get; set; } = LlmDefaults.Temperature;
    public int ContextWindowSize { get; set; } = LlmDefaults.ContextWindowSize;
    public int NumPredict { get; set; } = LlmDefaults.NumPredict;
    public int? MaxContentTokens { get; set; }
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
    public bool EnableCloudFallback { get; set; } = LlmDefaults.EnableCloudFallback;
    public bool EnableCostTracking { get; set; } = LlmDefaults.EnableCostTracking;
    public string ServerSelectionStrategy { get; set; } = LlmDefaults.ServerSelectionStrategy.ToString();
    public bool EnableLlmUrlRanking { get; set; } = LlmDefaults.EnableLlmUrlRanking;
    public int MaxLlmUrlRankingCallsPerRun { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerRun;
    public int MaxLlmUrlRankingCallsPerDomain { get; set; } = LlmDefaults.MaxLlmUrlRankingCallsPerDomain;
    public int LlmUrlRankingBatchSize { get; set; } = LlmDefaults.LlmUrlRankingBatchSize;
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
}

/// <summary>
/// Exportable service URL configuration.
/// </summary>
public class ServiceUrlConfigurationExportDto
{
    public string QdrantUrl { get; set; } = "http://localhost:6333";
    public string FlareSolverrUrl { get; set; } = "http://localhost:8191";
    public string BackendUrl { get; set; } = "http://localhost:5000";
    public string RedisUrl { get; set; } = "redis://localhost:6379";
    public string QdrantUrlExternal { get; set; } = "http://localhost:6333";
    public string FlareSolverrUrlExternal { get; set; } = "http://localhost:8191";
    public string RedisUrlExternal { get; set; } = "redis://localhost:6379";
    public bool QdrantEnabled { get; set; } = true;
    public bool RedisEnabled { get; set; } = true;
    public bool FlareSolverrEnabled { get; set; } = true;
    public int ConnectionTimeoutSeconds { get; set; } = 30;
    public int ReadTimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// Exportable scraper service configuration (excludes sensitive proxy credentials).
/// </summary>
public class ScraperServiceConfigurationExportDto
{
    public string PythonServiceUrl { get; set; } = "http://127.0.0.1:8001";
    public int PythonServicePort { get; set; } = 8001;
    public int DelayBetweenRequests { get; set; } = 2000;
    public int RequestTimeout { get; set; } = 45000;
    public int RetryAttempts { get; set; } = 3;
    public int MaxPagesPerScraper { get; set; } = 50;
    public int MaxDepth { get; set; } = 3;
    public int MaxListingsToProcess { get; set; } = 200;
    public float ScoreThreshold { get; set; } = 0.3f;
    public float RelevanceThreshold { get; set; } = 0.4f;
    public bool SimulateUser { get; set; } = true;
    public bool Headless { get; set; } = true;
    public bool RespectRobotsTxt { get; set; } = false;
    public bool EnableSessionPersistence { get; set; } = true;
    public string UserAgent { get; set; } = "";
    public bool EnableProxies { get; set; } = false;
    public string ProxyProvider { get; set; } = "iproyal";
    public string ProxyEndpoint { get; set; } = "";
    public int StreamCompressionThresholdBytes { get; set; } = 32_768;
}

/// <summary>
/// Exportable image processing configuration (excludes cloud storage credentials).
/// </summary>
public class ImageProcessingConfigurationExportDto
{
    public string StorageType { get; set; } = "Local";
    public string LocalImagePath { get; set; } = "wwwroot/images";
    public string LocalImageUrl { get; set; } = "/images";
    public string ProcessedImagePath { get; set; } = "wwwroot/images/processed";
    public string ProcessedImageUrl { get; set; } = "/images/processed";
    public string CdnBaseUrl { get; set; } = "";
    public string? AzureContainerName { get; set; }
    public string AwsRegion { get; set; } = "us-east-1";
    public string? AwsBucketName { get; set; }
    public string? GcsProjectId { get; set; }
    public string? GcsBucketName { get; set; }
    public int MaxConcurrentUploads { get; set; } = 5;
    public long MaxImageSizeBytes { get; set; } = 52428800;
    public int MaxConcurrentProcessing { get; set; } = 3;
    public int ImageQuality { get; set; } = 85;
    public string OutputFormat { get; set; } = "webp";
    public string WatermarkText { get; set; } = "SailNexus.com";
    public bool EnableAutoProcessing { get; set; } = true;
    public int BackgroundProcessingInterval { get; set; } = 30;
    public int BackgroundBatchSize { get; set; } = 10;
    public int MaxConcurrentDownloads { get; set; } = 5;
    public int ImageDownloadTimeout { get; set; } = 30;
    public int ImageDownloadRetryAttempts { get; set; } = 3;
    public bool EnableUrlValidation { get; set; } = true;
    public int UrlValidationTimeout { get; set; } = 4;
    public int MaxConcurrentValidation { get; set; } = 10;
    public bool AllowDownloadOnValidationTimeout { get; set; } = true;
    public string VisionAnalysisModel { get; set; } = LlmDefaults.VisionModelName;
    public int MaxConcurrentVisionAnalysis { get; set; } = 2;
    public int VisionAnalysisTimeout { get; set; } = 60;
    public bool AutoSetPrimaryImage { get; set; } = true;
    public bool AutoReorderImages { get; set; } = true;
    public int MinQualityScore { get; set; } = 30;
}

/// <summary>
/// Exportable quality thresholds configuration.
/// </summary>
public class QualityThresholdsConfigurationExportDto
{
    public float SailboatQualityThreshold { get; set; } = 25.0f;
    public float GeneralQualityThreshold { get; set; } = 35.0f;
    public float BoatListingThreshold { get; set; } = 25.0f;
    public float YachtListingThreshold { get; set; } = 25.0f;
    public float MinConfidenceScore { get; set; } = 0.5f;
    public float ConfidenceValidityThreshold { get; set; } = 0.2f;
    public float SuccessRateThreshold { get; set; } = 0.8f;
    public float FieldSuccessRateThreshold { get; set; } = 0.6f;
    public int MinimumYear { get; set; } = 1950;
    public int MaximumYear { get; set; } = 2030;
    public float ExtractionAutoApprovalThreshold { get; set; } = 0.9f;
    public float ExtractionReviewThreshold { get; set; } = 0.7f;
    public float ExtractionRejectionThreshold { get; set; } = 0.3f;
    public decimal MinPrice { get; set; } = 0m;
    public decimal MaxPrice { get; set; } = 100000000m;
    public decimal MinLength { get; set; } = 10m;
    public decimal MaxLength { get; set; } = 200m;
    public string RequiredFields { get; set; } = "[\"title\", \"price\"]";
}

/// <summary>
/// Exportable resilience configuration.
/// </summary>
public class ResilienceConfigurationExportDto
{
    public int MaxRetries { get; set; } = 3;
    public int BaseDelaySeconds { get; set; } = 1;
    public int MaxDelaySeconds { get; set; } = 30;
    public int TimeoutSeconds { get; set; } = 30;
    public int CircuitBreakerFailureThreshold { get; set; } = 5;
    public int CircuitBreakerDurationSeconds { get; set; } = 60;
    public bool EnableCircuitBreaker { get; set; } = true;
    public int BulkheadMaxParallelization { get; set; } = 10;
    public int BulkheadMaxQueuingActions { get; set; } = 20;
    public int PythonScraperMaxRetries { get; set; } = 10;
    public int PythonScraperBaseDelay { get; set; } = 2;
    public int PythonScraperMaxDelay { get; set; } = 60;
    public int PythonScraperTimeout { get; set; } = 300;
    public int PythonScraperCBDuration { get; set; } = 120;
}
