using System.Text.Json.Serialization;
using SailNexus.Models.Configuration;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// Aggregate payload returned by <c>GET /api/config/bootstrap/python</c>.
/// Replaces the 11 separate <c>/python</c> endpoints with a single round-trip.
///
/// Every section is shaped exactly the way the Python side's
/// <c>config.schema.BootstrapPayload</c> Pydantic model expects it:
///
/// - Field names use camelCase (default JSON serializer naming).
/// - JSON-string columns (like <c>domainTimeoutMultipliersJson</c> on the
///  AntiBot entity) are pre-parsed into proper nested objects so the Python
///  side doesn't have to parse strings with error-prone fallbacks.
/// - Lists (servers, providers, model type routes, proxy providers) are
///  returned as arrays of objects.
///
/// These DTOs are dedicated to this wire format. The existing admin UI DTOs
/// (<see cref="LlmConfigurationDto"/>, <see cref="AntiBotConfigurationDto"/>,
/// etc.) are unchanged — they serve the admin CRUD path. Duplication between
/// the two sets of DTOs is intentional and acceptable: they serve different
/// consumers with different shapes.
/// </summary>
public sealed record PythonBootstrapDto(
    string SchemaVersion,
    string GeneratedAt,
    PythonLlmConfigDto Llm,
    PythonAntiBotConfigDto AntiBot,
    PythonResilienceConfigDto Resilience,
    PythonQualityThresholdsConfigDto QualityThresholds,
    PythonImageProcessingConfigDto ImageProcessing,
    PythonScrapingBehaviorConfigDto ScrapingBehavior,
    PythonScraperServiceConfigDto ScraperService,
    PythonServiceUrlConfigDto ServiceUrls,
    PythonSystemSettingsConfigDto SystemSettings,
    PythonEnumConfigDto Enums,
    IReadOnlyList<PythonProxyProviderConfigDto> ProxyProviders,
    PythonExtractionSet Extraction,
    PythonToolCallingConfigDto ToolCalling,
    PythonStartupRetryConfigDto StartupRetry,
    PythonQdrantConfigDto Qdrant,
    PythonConfigPollingConfigDto ConfigPolling
);

// Boot-time retry policy for the Python scraper. Mirrors
// scraper_service.config.schema.StartupRetryConfigSchema.
public sealed record PythonStartupRetryConfigDto(
    int MaxRetries,
    double RetryDelaySeconds
);

// Qdrant circuit breaker + op timeout knobs. Mirrors
// scraper_service.config.schema.QdrantConfigSchema.
public sealed record PythonQdrantConfigDto(
    int FailureThreshold,
    double RecoveryTimeout,
    double OperationTimeout
);

// Backend health-poll HTTP timeout. Mirrors
// scraper_service.config.schema.ConfigPollingConfigSchema.
public sealed record PythonConfigPollingConfigDto(
    double HttpTimeoutSeconds
);

// Tool calling — limits sourced from DB, not from Python constants.

public sealed record PythonToolCallingConfigDto(
    bool IsEnabled,
    int MaxIterations,
    int MaxToolCallsPerIteration,
    int MaxToolResultLength,
    int VisionMaxTokens,
    int ToolTimeoutSeconds,
    int RateLimitDelayMs,
    int MaxResultsPerTool
);

// Extraction templates — full set with nested field schemas, enum
// mappings, cleaning rules, and site profiles.

/// <summary>
/// The complete set of extraction-pipeline rows the Python side needs.
/// Ships as a single nested object rather than 7 separate top-level fields
/// so the shape on the wire mirrors how the Python ExtractionPipeline
/// consumes it: look up a template by key, then walk the nested structure.
/// </summary>
public sealed record PythonExtractionSet(
    IReadOnlyList<PythonContentTypeDto> ContentTypes,
    IReadOnlyList<PythonTruncationPolicyDto> TruncationPolicies,
    IReadOnlyList<PythonPromptTemplateDto> PromptTemplates,
    IReadOnlyList<PythonExtractionTemplateDto> ExtractionTemplates,
    IReadOnlyList<PythonEnumMappingGroupDto> EnumMappingGroups,
    IReadOnlyList<PythonCleaningRuleDto> GlobalCleaningRules,
    IReadOnlyList<PythonSiteProfileDto> SiteProfiles
);

public sealed record PythonContentTypeDto(
    int Id,
    string Name,
    string? Description
);

public sealed record PythonTruncationPolicyDto(
    int Id,
    string Name,
    string? Description,
    bool PreserveBeginning,
    bool PreserveEnding,
    decimal BeginningRatio,
    decimal EndingRatio,
    int SafetyMarginTokens,
    string TruncationMarker
);

public sealed record PythonPromptTemplateDto(
    int Id,
    string Name,
    string? Description,
    int ContentTypeId,
    string SystemPrompt,
    string UserPromptTemplate,
    string? SchemaText,
    int MeasuredOverheadTokens,
    bool IsActive
);

public sealed record PythonExtractionTemplateDto(
    int Id,
    string Key,
    string DisplayName,
    string? Description,
    int ContentTypeId,
    int PromptTemplateId,
    int TruncationPolicyId,
    string? QualityWeightsJson,
    string? QualityThresholdsJson,
    bool IsActive,
    IReadOnlyList<PythonFieldSchemaDto> FieldSchemas,
    IReadOnlyList<PythonCleaningRuleDto> CleaningRules
);

public sealed record PythonFieldSchemaDto(
    int Id,
    string FieldName,
    string DataType,
    bool Required,
    string? Description,
    double? MinValue,
    double? MaxValue,
    int? EnumMappingGroupId,
    string? AliasesJson,
    int DisplayOrder
);

public sealed record PythonEnumMappingGroupDto(
    int Id,
    string Name,
    string? Description,
    string CanonicalValuesJson,
    IReadOnlyList<PythonEnumMappingDto> Mappings
);

public sealed record PythonEnumMappingDto(
    int Id,
    string RawValue,
    string CanonicalValue,
    decimal Confidence
);

public sealed record PythonCleaningRuleDto(
    int Id,
    string Name,
    string? Description,
    string Pattern,
    string PatternType,
    string Action,
    string? ReplacementText,
    int Priority,
    int? ExtractionTemplateId,
    bool IsActive
);

public sealed record PythonSiteProfileDto(
    int Id,
    string Domain,
    string? Description,
    int ExtractionTemplateId,
    int? OverridePromptTemplateId,
    string? OverrideCleaningRuleIdsJson,
    string? OverrideLlmConfigJson,
    string? PreExtractionHook,
    string? ContentSelectorOverride,
    bool IsActive
);

// LLM configuration — the big one.

public sealed record PythonLlmConfigDto(
    string ModelName,
    string VisionModelName,
    bool VisionEnabled,
    string EmbeddingModelName,
    bool EmbeddingEnabled,
    int EmbeddingDimension,
    int EmbeddingTimeoutSeconds,
    int EmbeddingContextSize,
    int MaxTokens,
    float Temperature,
    int ContextWindowSize,
    int NumPredict,
    int? MaxContentTokens,
    int TopK,
    float TopP,
    int TimeoutSeconds,
    int ConditionAnalysisTimeoutSeconds,
    int MarketPredictionTimeoutSeconds,
    int MarketContextTimeoutSeconds,
    int NegotiationStrategyTimeoutSeconds,
    int AuthenticityCheckTimeoutSeconds,
    int NaturalLanguageSearchTimeoutSeconds,
    int DataExtractionTimeoutSeconds,
    int SailboatDataExtractionTimeoutSeconds,
    int EnrichmentTotalTimeoutSeconds,
    int BoatResearchTimeoutSeconds,
    int TextGenerationTimeoutSeconds,
    int SemanticRecommendationsTimeoutSeconds,
    int SemanticSearchTimeoutSeconds,
    int SemanticInvestmentAnalysisTimeoutSeconds,
    int SemanticTrackingTimeoutSeconds,
    bool IsEnabled,
    bool AutoDownloadModels,
    bool EnableCloudFallback,
    bool EnableCostTracking,
    string ServerSelectionStrategy,
    bool EnableLlmUrlRanking,
    int MaxLlmUrlRankingCallsPerRun,
    int MaxLlmUrlRankingCallsPerDomain,
    int LlmUrlRankingBatchSize,
    double UrlPatternCacheMinConfidence,
    int UrlPatternCacheMinSupport,
    int UrlPatternStalenessDays,
    bool EnableUrlEmbeddingFastPath,
    int ExtractionMaxRetries,
    int ExtractionRetryDelaySeconds,
    int ExtractionCircuitBreakerFailureThreshold,
    int ExtractionCircuitBreakerRecoverySeconds,
    int ExtractionCircuitBreakerSuccessThreshold,
    int ExtractionPatternCacheTtlSeconds,
    int ExtractionPatternCacheMaxEntries,
    float ExtractionPatternMinSimilarity,
    float ExtractionBaseConfidence,
    float SailboatDataQualityThreshold,
    double SimilarityFallbackMultiplier,
    int? DefaultProviderId,
    int? TextProviderId,
    int? EmbeddingProviderId,
    int? VisionProviderId,
    // Per-model embedding vector dimensions (filename → dim). Python
    // resolves Qdrant collection sizing from this map using the active
    // embedding model; falls back to EmbeddingDimension when the map
    // has no entry for a given model.
    IReadOnlyDictionary<string, int> EmbeddingDimensions,
    IReadOnlyList<PythonLlmServerDto> Servers,
    IReadOnlyList<PythonLlmProviderDto> Providers,
    IReadOnlyList<PythonModelTypeRouteDto> ModelTypeRoutes
);

public sealed record PythonLlmServerDto(
    int Id,
    string Name,
    string Url,
    string ServerType,
    bool IsEnabled,
    int Priority,
    int MaxConcurrentRequests,
    // Bearer token the Python local_transport sends in Authorization on
    // every /v1/* request to this server. Null/empty means "no auth" —
    // intended for BYO servers on trusted LANs that don't require it.
    // Managed llama-server instances always have a key here.
    string? ApiKey,
    // ID of the ManagedLlmInstance row that owns this server, if any.
    // Non-null means "this server is supervised by ManagedLlmOrchestrator
    // and the router should call POST /api/managed-llm/instances/{id}/touch
    // on every routed request so the idle reaper has data". Null = BYO
    // (Ollama on the LAN, cloud provider, etc.).
    int? ManagedInstanceId
);

public sealed record PythonLlmProviderDto(
    int Id,
    string Name,
    string ProviderType,
    bool IsEnabled,
    int Priority,
    string? BaseUrl,
    string? DefaultModel
);

public sealed record PythonModelTypeRouteDto(
    int Id,
    string ModelType,
    string TargetType,
    int? ProviderId,
    int? ServerId,
    string? ServerUrl,
    int Priority,
    bool IsEnabled,
    string? ModelName
);

// Anti-bot — JSON columns pre-parsed into typed maps.

public sealed record PythonAntiBotConfigDto(
    string DefaultFetchStrategy,
    bool EnableSessionWarmup,
    int WarmupTimeoutMs,
    int SessionTtlSeconds,
    int MaxSessionsPerDomain,
    int RateLimitMinDelayMs,
    int RateLimitMaxDelayMs,
    int RateLimitMaxConcurrentPerDomain,
    int CircuitBreakerOpenSeconds,
    int CircuitBreakerBotDetectionOpenSeconds,
    int CircuitBreakerGeoBlockOpenSeconds,
    int CircuitBreakerCloudflareOpenSeconds,
    int CircuitBreakerRateLimitOpenSeconds,
    int StrategyLearnerTtlSeconds,
    int FetchTimeoutBaseMs,
    int FetchTimeoutCapMs,
    int FetchHttpBufferMs,
    int DirectHttpConnectTimeoutMs,
    int FlareSolverrCreateSessionTimeoutMs,
    int FlareSolverrDestroySessionTimeoutMs,
    int FlareSolverrListSessionsTimeoutMs,
    int FlareSolverrHealthCheckTimeoutMs,
    int SessionCleanupIntervalSeconds,
    int CircuitBreakerGenericFailureThreshold,
    int CircuitBreakerCloudflareFailureThreshold,
    int CircuitBreakerBotDetectionFailureThreshold,
    int CircuitBreakerGeoBlockFailureThreshold,
    int CircuitBreakerRateLimitFailureThreshold,
    IReadOnlyDictionary<string, double> DomainTimeoutMultipliers,
    IReadOnlyDictionary<string, string> ProtectedDomains,
    IReadOnlyDictionary<string, Dictionary<string, object>> DomainProxyRequirements,
    string CurrentChromeUaWindows,
    string CurrentChromeUaMac,
    string CurrentFirefoxUaWindows
);

// Resilience.

public sealed record PythonResilienceConfigDto(
    int MaxRetries,
    int BaseDelaySeconds,
    int MaxDelaySeconds,
    int TimeoutSeconds,
    int CircuitBreakerFailureThreshold,
    int CircuitBreakerDurationSeconds,
    bool EnableCircuitBreaker,
    int BulkheadMaxParallelization,
    int BulkheadMaxQueuingActions,
    int PythonScraperMaxRetries,
    int PythonScraperBaseDelay,
    int PythonScraperMaxDelay,
    int PythonScraperTimeout,
    int PythonScraperCbDuration
);

// Quality thresholds.

public sealed record PythonQualityThresholdsConfigDto(
    double SailboatQualityThreshold,
    double GeneralQualityThreshold,
    double BoatListingThreshold,
    double YachtListingThreshold,
    double MinConfidenceScore,
    double ConfidenceValidityThreshold,
    double SuccessRateThreshold,
    double FieldSuccessRateThreshold,
    double ExtractionAutoApprovalThreshold,
    double ExtractionReviewThreshold,
    double ExtractionRejectionThreshold,
    int MinimumYear,
    int MaximumYear,
    decimal MinPrice,
    decimal MaxPrice,
    decimal MinLength,
    decimal MaxLength,
    string RequiredFields
);

// Image processing.

public sealed record PythonImageProcessingConfigDto(
    string StorageType,
    string LocalImagePath,
    string LocalImageUrl,
    string ProcessedImagePath,
    string ProcessedImageUrl,
    int MaxConcurrentUploads,
    long MaxImageSizeBytes,
    int MaxConcurrentProcessing,
    int ImageQuality,
    string OutputFormat,
    string WatermarkText,
    bool EnableAutoProcessing,
    int BackgroundProcessingInterval,
    int BackgroundBatchSize,
    int MaxConcurrentDownloads,
    int ImageDownloadTimeout,
    int ImageDownloadRetryAttempts,
    string VisionAnalysisModel,
    int MaxConcurrentVisionAnalysis,
    int VisionAnalysisTimeout,
    bool AutoSetPrimaryImage,
    bool AutoReorderImages,
    int MinQualityScore,
    bool EnableUrlValidation,
    int UrlValidationTimeout,
    int MaxConcurrentValidation,
    bool AllowDownloadOnValidationTimeout
);

// Scraping behavior.

public sealed record PythonScrapingBehaviorConfigDto(
    int DefaultPageTimeoutMs,
    int BoatDataPageTimeoutMs,
    int DiscoveryPageTimeoutMs,
    int ListingPageTimeoutMs,
    int ShortPageTimeoutMs,
    int MinRequestDelayMs,
    int MaxRequestDelayMs,
    int PageNavigationDelayMs,
    int ShortDelayMs,
    int DiscoveryDelayMs,
    int TemplateMaxPages,
    int TemplateMinDelayMs,
    int TemplateMaxDelayMs,
    int SessionRotationInterval,
    int DefaultRequestsPerMinute,
    int DefaultItemsPerMinute,
    int DefaultScrapeTimeSeconds,
    int MinValidYear,
    int MaxValidLength,
    int QualityFlagMissingFieldCount,
    int QualityFlagMinScore,
    int MaxConcurrentImageDownloads,
    long MaxImageSizeBytes
);

// Scraper service.

public sealed record PythonScraperServiceConfigDto(
    string PythonServiceUrl,
    int PythonServicePort,
    int DelayBetweenRequests,
    int RequestTimeout,
    int RetryAttempts,
    int MaxPagesPerScraper,
    int MaxDepth,
    int MaxListingsToProcess,
    double ScoreThreshold,
    double RelevanceThreshold,
    bool SimulateUser,
    bool Headless,
    bool RespectRobotsTxt,
    bool EnableSessionPersistence,
    string UserAgent,
    bool EnableProxies,
    string ProxyProvider,
    string ProxyEndpoint,
    int StreamCompressionThresholdBytes
);

// Service URLs — chooses internal vs external based on ASPNETCORE_ENVIRONMENT.

public sealed record PythonServiceUrlConfigDto(
    string QdrantUrl,
    bool QdrantEnabled,
    string FlaresolverrUrl,
    bool FlaresolverrEnabled,
    string RedisUrl,
    bool RedisEnabled,
    string BackendUrl,
    int ConnectionTimeoutSeconds,
    int ReadTimeoutSeconds
);

// Proxy providers — list, one record per configured provider row.

public sealed record PythonProxyProviderConfigDto(
    int Id,
    string ProviderType,
    string Name,
    bool IsEnabled,
    string Username,
    string Password,
    string ApiKey,
    string ProxyHost,
    int ProxyPort,
    string Protocol,
    string Country,
    string SessionType,
    int SessionDurationMinutes,
    string ProxyUrl,
    int MaxRequestsPerMinute,
    int MaxConcurrentConnections,
    int ConnectionTimeoutSeconds
);

// System settings.

public sealed record PythonSystemSettingsConfigDto(
    int Id,
    string ApplicationName,
    string Environment,
    string Timezone,
    int MaxConcurrentScrapers,
    int DefaultTimeout,
    int RetryAttempts,
    bool EnableLogging,
    string LogLevel,
    string LoadBalancingStrategy,
    int MinDelayBetweenScrapersSeconds
);

// Enum metadata.

public sealed record PythonEnumConfigDto(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Enums
);
