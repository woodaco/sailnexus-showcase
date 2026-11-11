using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Batch bootstrap endpoint for the Python scraper service.
///
/// Replaces the 11 per-section <c>/python</c> endpoints
/// (<c>/api/llmconfiguration/python</c>, <c>/api/antibotconfiguration/python</c>,
/// etc.) with a single round-trip that returns every config section the scraper
/// needs in one payload. Python's <c>ConfigLoader.startup_load()</c> hits this
/// exactly once at startup and again on hot-reload webhooks.
///
/// The shape of the response matches the Python
/// <c>config.schema.BootstrapPayload</c> Pydantic model field-for-field.
/// Anything you add to one side MUST be added to the other in the same commit.
/// The Python-side Pydantic strict validator will raise loudly if a field is
/// missing or has the wrong type.
///
/// JSON-string columns on the entity side (e.g. AntiBot's
/// <c>DomainTimeoutMultipliersJson</c>) are pre-parsed into typed dictionaries
/// before serialization so the Python side gets native nested objects — no
/// error-prone client-side JSON-string reparsing.
/// </summary>
[ApiController]
[Route("api/config")]
[Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
public class PythonBootstrapController : ApiControllerBase
{
    // Config-family narrow managers (T-0688 Wave F sub-slice 2 owns these).
    private readonly IAntiBotConfigurationManager _antiBotConfig;
    private readonly IReliabilityConfigurationManager _reliabilityConfig;
    private readonly IImageProcessingConfigurationManager _imageConfig;
    private readonly IScrapingBehaviorConfigurationManager _scrapingBehaviorConfig;
    private readonly IScraperServiceConfigurationManager _scraperServiceConfig;
    private readonly IServiceUrlConfigurationManager _serviceUrlConfig;
    private readonly IProxyProviderConfigurationManager _proxyProviderConfig;
    private readonly ISystemSettingsManager _systemSettingsManager;
    private readonly IToolCallingConfigurationManager _toolCallingConfig;

    // LLM-family narrow managers (T-0688 Wave F sub-slice 1 — sibling agent).
    private readonly ILlmConfigurationManager _llmConfig;
    private readonly ILlmServerManager _llmServerManager;
    private readonly ILlmProviderManager _llmProviderManager;
    private readonly ILlmModelRouteManager _llmModelRouteManager;

    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cacheService;
    private readonly ILogger<PythonBootstrapController> _logger;

    public PythonBootstrapController(
        IAntiBotConfigurationManager antiBotConfig,
        IReliabilityConfigurationManager reliabilityConfig,
        IImageProcessingConfigurationManager imageConfig,
        IScrapingBehaviorConfigurationManager scrapingBehaviorConfig,
        IScraperServiceConfigurationManager scraperServiceConfig,
        IServiceUrlConfigurationManager serviceUrlConfig,
        IProxyProviderConfigurationManager proxyProviderConfig,
        ISystemSettingsManager systemSettingsManager,
        IToolCallingConfigurationManager toolCallingConfig,
        ILlmConfigurationManager llmConfig,
        ILlmServerManager llmServerManager,
        ILlmProviderManager llmProviderManager,
        ILlmModelRouteManager llmModelRouteManager,
        SailboatNexusContext context,
        ICacheService cacheService,
        ILogger<PythonBootstrapController> logger)
    {
        _antiBotConfig = antiBotConfig;
        _reliabilityConfig = reliabilityConfig;
        _imageConfig = imageConfig;
        _scrapingBehaviorConfig = scrapingBehaviorConfig;
        _scraperServiceConfig = scraperServiceConfig;
        _serviceUrlConfig = serviceUrlConfig;
        _proxyProviderConfig = proxyProviderConfig;
        _systemSettingsManager = systemSettingsManager;
        _toolCallingConfig = toolCallingConfig;
        _llmConfig = llmConfig;
        _llmServerManager = llmServerManager;
        _llmProviderManager = llmProviderManager;
        _llmModelRouteManager = llmModelRouteManager;
        _context = context;
        _cacheService = cacheService;
        _logger = logger;
    }

    [HttpGet("bootstrap/python")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<PythonBootstrapDto>> GetBootstrap(CancellationToken cancellationToken)
    {
        try
        {
            // Sequential fetch — the ConfigurationManager and the extraction
            // queries share the same scoped DbContext, so parallel Task.WhenAll
            // blows up with "A second operation was started on this context".
            // Each fetch is a single small query, so sequential is fast enough.
            var llmConfig = await _llmConfig.GetLlmConfigurationAsync(cancellationToken);
            var llmServers = await _llmServerManager.GetEnabledLlmServersForPythonAsync(cancellationToken);
            var llmProviders = await _llmProviderManager.GetEnabledLlmProvidersForPythonAsync(cancellationToken);
            var modelTypeRoutes = await _llmModelRouteManager.GetAllModelTypeRoutesAsync(cancellationToken);
            var antiBot = await _antiBotConfig.GetAntiBotConfigurationAsync(cancellationToken);
            var resilience = await _reliabilityConfig.GetResilienceConfigurationAsync(cancellationToken);
            var quality = await _reliabilityConfig.GetQualityThresholdsConfigurationAsync(cancellationToken);
            var image = await _imageConfig.GetImageProcessingConfigurationAsync(cancellationToken);
            var scrapingBehavior = await _scrapingBehaviorConfig.GetScrapingBehaviorConfigurationAsync(cancellationToken);
            var scraperService = await _scraperServiceConfig.GetScraperServiceConfigurationAsync(cancellationToken);
            var serviceUrls = await _serviceUrlConfig.GetServiceUrlConfigurationAsync(cancellationToken);
            var proxyProviders = await _proxyProviderConfig.GetAllProxyProvidersAsync(cancellationToken);
            var systemSettings = await _systemSettingsManager.GetSystemSettingsAsync(cancellationToken);
            var toolCalling = await _toolCallingConfig.GetToolCallingConfigurationAsync(cancellationToken);
            var startupRetry = await _reliabilityConfig.GetStartupRetryConfigurationAsync(cancellationToken);
            var qdrant = await _reliabilityConfig.GetQdrantConfigurationAsync(cancellationToken);
            var configPolling = await _reliabilityConfig.GetConfigPollingConfigurationAsync(cancellationToken);

            // Enum metadata is cached separately.
            var enums = await _cacheService.GetOrSetAsync(
                "enum:metadata:python:bootstrap",
                () => Task.FromResult(BuildEnumMapping()),
                TimeSpan.FromHours(24));

            // Extraction templates (Phase 2): fetched directly from the context
            // because they use nested navigation properties that are cleaner
            // to Include() here than to route through the ConfigurationManager.
            var extraction = await BuildExtractionSetAsync(cancellationToken);

            // Embedding-model context size — the Python EmbeddingPreprocessor uses
            // this to decide when to chunk long inputs. Derive from the LlmModelFile
            // row whose filename matches the configured embedding model, falling
            // back to a conservative 8192 (the current Nomic default). External
            // servers like the fleet gate don't have a managed model file row; 8192 is
            // also a safe default for those.
            var embeddingContextSize = await _context.LlmModelFiles
                .Where(f => f.FileName == llmConfig.EmbeddingModelName || f.DisplayName == llmConfig.EmbeddingModelName)
                .Select(f => f.RecommendedContextSize)
                .FirstOrDefaultAsync(cancellationToken) ?? 8192;

            // Per-model embedding dimensions keyed by filename — Python sizes
            // Qdrant collections from this map using the active embedding
            // model name. Empty dict when no managed embedding model is
            // present; Python falls back to the global EmbeddingDimension.
            var embeddingDimensions = await _context.LlmModelFiles
                .Where(f => f.EmbeddingDimension != null)
                .ToDictionaryAsync(f => f.FileName, f => f.EmbeddingDimension!.Value, cancellationToken);

            var payload = new PythonBootstrapDto(
                SchemaVersion: "1",
                GeneratedAt: DateTime.UtcNow.ToString("O"),
                Llm: MapLlm(llmConfig, llmServers, llmProviders, modelTypeRoutes, embeddingContextSize, embeddingDimensions),
                AntiBot: MapAntiBot(antiBot),
                Resilience: MapResilience(resilience),
                QualityThresholds: MapQualityThresholds(quality),
                ImageProcessing: MapImageProcessing(image),
                ScrapingBehavior: MapScrapingBehavior(scrapingBehavior),
                ScraperService: MapScraperService(scraperService),
                ServiceUrls: MapServiceUrls(serviceUrls),
                SystemSettings: MapSystemSettings(systemSettings),
                Enums: new PythonEnumConfigDto(enums),
                ProxyProviders: proxyProviders.Select(MapProxyProvider).ToList(),
                Extraction: extraction,
                ToolCalling: MapToolCalling(toolCalling),
                StartupRetry: new PythonStartupRetryConfigDto(
                    MaxRetries: startupRetry.MaxRetries,
                    RetryDelaySeconds: startupRetry.RetryDelaySeconds),
                Qdrant: new PythonQdrantConfigDto(
                    FailureThreshold: qdrant.FailureThreshold,
                    RecoveryTimeout: qdrant.RecoveryTimeout,
                    OperationTimeout: qdrant.OperationTimeout),
                ConfigPolling: new PythonConfigPollingConfigDto(
                    HttpTimeoutSeconds: configPolling.HttpTimeoutSeconds));

            return Ok(payload);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Python scraper subprocess commonly drops this GET when it exits
            // or restarts mid-fetch — not an error, just aborted I/O.
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            // W4-21: don't echo ex.Message back over the wire — it can leak
            // SQL details, connection strings, file paths. The trace id ties
            // the client error back to the structured log entry.
            var traceId = HttpContext.TraceIdentifier;
            _logger.LogError(ex, "Error building Python bootstrap payload (traceId={TraceId})", traceId);
            var response = ApiResponse<object>.Fail(
                "Failed to build bootstrap payload. See server logs for details.",
                "BOOTSTRAP_BUILD_FAILED");
            response.Error!.TraceId = traceId;
            return StatusCode(500, response);
        }
    }

    // ── Mappers ─────────────────────────────────────────────────────────

    private static PythonLlmConfigDto MapLlm(
        LlmConfiguration cfg,
        IReadOnlyList<LlmServer> servers,
        IReadOnlyList<LlmProvider> providers,
        IReadOnlyList<ModelTypeRoute> routes,
        int embeddingContextSize,
        IReadOnlyDictionary<string, int> embeddingDimensions)
    {
        return new PythonLlmConfigDto(
            ModelName: cfg.ModelName,
            VisionModelName: cfg.VisionModelName,
            VisionEnabled: cfg.VisionEnabled,
            EmbeddingModelName: cfg.EmbeddingModelName,
            EmbeddingEnabled: cfg.EmbeddingEnabled,
            EmbeddingDimension: cfg.EmbeddingDimension,
            EmbeddingTimeoutSeconds: cfg.EmbeddingTimeoutSeconds,
            EmbeddingContextSize: embeddingContextSize,
            MaxTokens: cfg.MaxTokens,
            Temperature: cfg.Temperature,
            ContextWindowSize: cfg.ContextWindowSize,
            NumPredict: cfg.NumPredict,
            MaxContentTokens: cfg.MaxContentTokens,
            TopK: cfg.TopK,
            TopP: cfg.TopP,
            TimeoutSeconds: cfg.TimeoutSeconds,
            ConditionAnalysisTimeoutSeconds: cfg.ConditionAnalysisTimeoutSeconds,
            MarketPredictionTimeoutSeconds: cfg.MarketPredictionTimeoutSeconds,
            MarketContextTimeoutSeconds: cfg.MarketContextTimeoutSeconds,
            NegotiationStrategyTimeoutSeconds: cfg.NegotiationStrategyTimeoutSeconds,
            AuthenticityCheckTimeoutSeconds: cfg.AuthenticityCheckTimeoutSeconds,
            NaturalLanguageSearchTimeoutSeconds: cfg.NaturalLanguageSearchTimeoutSeconds,
            DataExtractionTimeoutSeconds: cfg.DataExtractionTimeoutSeconds,
            SailboatDataExtractionTimeoutSeconds: cfg.SailboatDataExtractionTimeoutSeconds,
            EnrichmentTotalTimeoutSeconds: cfg.EnrichmentTotalTimeoutSeconds,
            BoatResearchTimeoutSeconds: cfg.BoatResearchTimeoutSeconds,
            TextGenerationTimeoutSeconds: cfg.TextGenerationTimeoutSeconds,
            SemanticRecommendationsTimeoutSeconds: cfg.SemanticRecommendationsTimeoutSeconds,
            SemanticSearchTimeoutSeconds: cfg.SemanticSearchTimeoutSeconds,
            SemanticInvestmentAnalysisTimeoutSeconds: cfg.SemanticInvestmentAnalysisTimeoutSeconds,
            SemanticTrackingTimeoutSeconds: cfg.SemanticTrackingTimeoutSeconds,
            IsEnabled: cfg.IsEnabled,
            AutoDownloadModels: cfg.AutoDownloadModels,
            EnableCloudFallback: cfg.EnableCloudFallback,
            EnableCostTracking: cfg.EnableCostTracking,
            ServerSelectionStrategy: cfg.ServerSelectionStrategy.ToString(),
            EnableLlmUrlRanking: cfg.EnableLlmUrlRanking,
            MaxLlmUrlRankingCallsPerRun: cfg.MaxLlmUrlRankingCallsPerRun,
            MaxLlmUrlRankingCallsPerDomain: cfg.MaxLlmUrlRankingCallsPerDomain,
            LlmUrlRankingBatchSize: cfg.LlmUrlRankingBatchSize,
            UrlPatternCacheMinConfidence: cfg.UrlPatternCacheMinConfidence,
            UrlPatternCacheMinSupport: cfg.UrlPatternCacheMinSupport,
            UrlPatternStalenessDays: cfg.UrlPatternStalenessDays,
            EnableUrlEmbeddingFastPath: cfg.EnableUrlEmbeddingFastPath,
            ExtractionMaxRetries: cfg.ExtractionMaxRetries,
            ExtractionRetryDelaySeconds: cfg.ExtractionRetryDelaySeconds,
            ExtractionCircuitBreakerFailureThreshold: cfg.ExtractionCircuitBreakerFailureThreshold,
            ExtractionCircuitBreakerRecoverySeconds: cfg.ExtractionCircuitBreakerRecoverySeconds,
            ExtractionCircuitBreakerSuccessThreshold: cfg.ExtractionCircuitBreakerSuccessThreshold,
            ExtractionPatternCacheTtlSeconds: cfg.ExtractionPatternCacheTtlSeconds,
            ExtractionPatternCacheMaxEntries: cfg.ExtractionPatternCacheMaxEntries,
            ExtractionPatternMinSimilarity: cfg.ExtractionPatternMinSimilarity,
            ExtractionBaseConfidence: cfg.ExtractionBaseConfidence,
            SailboatDataQualityThreshold: cfg.SailboatDataQualityThreshold,
            SimilarityFallbackMultiplier: cfg.SimilarityFallbackMultiplier,
            DefaultProviderId: cfg.DefaultProviderId,
            TextProviderId: cfg.TextProviderId,
            EmbeddingProviderId: cfg.EmbeddingProviderId,
            VisionProviderId: cfg.VisionProviderId,
            EmbeddingDimensions: embeddingDimensions,
            Servers: servers.Select(s => new PythonLlmServerDto(
                Id: s.Id,
                Name: s.Name,
                Url: s.Url,
                ServerType: s.ServerType.ToString(),
                IsEnabled: s.IsEnabled,
                Priority: s.Priority,
                MaxConcurrentRequests: s.MaxConcurrentRequests,
                ApiKey: s.ApiKey,
                ManagedInstanceId: s.ManagedInstance?.Id
            )).ToList(),
            Providers: providers.Select(p => new PythonLlmProviderDto(
                Id: p.Id,
                Name: p.Name,
                ProviderType: p.ProviderType.ToString(),
                IsEnabled: p.IsEnabled,
                Priority: p.Priority,
                BaseUrl: p.BaseUrl,
                DefaultModel: p.DefaultModelId
            )).ToList(),
            ModelTypeRoutes: routes.Select(r => new PythonModelTypeRouteDto(
                Id: r.Id,
                ModelType: r.ModelType.ToString(),
                TargetType: r.TargetType.ToString(),
                ProviderId: r.ProviderId,
                ServerId: r.ServerId,
                ServerUrl: r.Server?.Url,
                Priority: r.Priority,
                IsEnabled: r.IsEnabled,
                ModelName: r.ModelId
            )).ToList()
        );
    }

    private static PythonAntiBotConfigDto MapAntiBot(AntiBotConfiguration cfg)
    {
        // Pre-parse the JSON-column fields into typed dictionaries so the
        // Python side gets native nested objects. Old Python code had a
        // _parse_json_dict helper with error fallback — now the parsing
        // happens once, server-side, and fails loudly if the stored JSON
        // is malformed.
        return new PythonAntiBotConfigDto(
            DefaultFetchStrategy: cfg.DefaultFetchStrategy,
            EnableSessionWarmup: cfg.EnableSessionWarmup,
            WarmupTimeoutMs: cfg.WarmupTimeoutMs,
            SessionTtlSeconds: cfg.SessionTtlSeconds,
            MaxSessionsPerDomain: cfg.MaxSessionsPerDomain,
            RateLimitMinDelayMs: cfg.RateLimitMinDelayMs,
            RateLimitMaxDelayMs: cfg.RateLimitMaxDelayMs,
            RateLimitMaxConcurrentPerDomain: cfg.RateLimitMaxConcurrentPerDomain,
            CircuitBreakerOpenSeconds: cfg.CircuitBreakerOpenSeconds,
            CircuitBreakerBotDetectionOpenSeconds: cfg.CircuitBreakerBotDetectionOpenSeconds,
            CircuitBreakerGeoBlockOpenSeconds: cfg.CircuitBreakerGeoBlockOpenSeconds,
            CircuitBreakerCloudflareOpenSeconds: cfg.CircuitBreakerCloudflareOpenSeconds,
            CircuitBreakerRateLimitOpenSeconds: cfg.CircuitBreakerRateLimitOpenSeconds,
            StrategyLearnerTtlSeconds: cfg.StrategyLearnerTtlSeconds,
            FetchTimeoutBaseMs: cfg.FetchTimeoutBaseMs,
            FetchTimeoutCapMs: cfg.FetchTimeoutCapMs,
            FetchHttpBufferMs: cfg.FetchHttpBufferMs,
            DirectHttpConnectTimeoutMs: cfg.DirectHttpConnectTimeoutMs,
            FlareSolverrCreateSessionTimeoutMs: cfg.FlareSolverrCreateSessionTimeoutMs,
            FlareSolverrDestroySessionTimeoutMs: cfg.FlareSolverrDestroySessionTimeoutMs,
            FlareSolverrListSessionsTimeoutMs: cfg.FlareSolverrListSessionsTimeoutMs,
            FlareSolverrHealthCheckTimeoutMs: cfg.FlareSolverrHealthCheckTimeoutMs,
            SessionCleanupIntervalSeconds: cfg.SessionCleanupIntervalSeconds,
            CircuitBreakerGenericFailureThreshold: cfg.CircuitBreakerGenericFailureThreshold,
            CircuitBreakerCloudflareFailureThreshold: cfg.CircuitBreakerCloudflareFailureThreshold,
            CircuitBreakerBotDetectionFailureThreshold: cfg.CircuitBreakerBotDetectionFailureThreshold,
            CircuitBreakerGeoBlockFailureThreshold: cfg.CircuitBreakerGeoBlockFailureThreshold,
            CircuitBreakerRateLimitFailureThreshold: cfg.CircuitBreakerRateLimitFailureThreshold,
            DomainTimeoutMultipliers: ParseJsonDict<double>(cfg.DomainTimeoutMultipliersJson, "DomainTimeoutMultipliersJson"),
            ProtectedDomains: ParseJsonDict<string>(cfg.ProtectedDomainsJson, "ProtectedDomainsJson"),
            DomainProxyRequirements: ParseDomainProxyRequirements(cfg.DomainProxyRequirementsJson),
            CurrentChromeUaWindows: cfg.CurrentChromeUaWindows,
            CurrentChromeUaMac: cfg.CurrentChromeUaMac,
            CurrentFirefoxUaWindows: cfg.CurrentFirefoxUaWindows
        );
    }

    private static PythonResilienceConfigDto MapResilience(SailNexus.Models.Configuration.ResilienceConfiguration cfg) => new(
        MaxRetries: cfg.MaxRetries,
        BaseDelaySeconds: cfg.BaseDelaySeconds,
        MaxDelaySeconds: cfg.MaxDelaySeconds,
        TimeoutSeconds: cfg.TimeoutSeconds,
        CircuitBreakerFailureThreshold: cfg.CircuitBreakerFailureThreshold,
        CircuitBreakerDurationSeconds: cfg.CircuitBreakerDurationSeconds,
        EnableCircuitBreaker: cfg.EnableCircuitBreaker,
        BulkheadMaxParallelization: cfg.BulkheadMaxParallelization,
        BulkheadMaxQueuingActions: cfg.BulkheadMaxQueuingActions,
        PythonScraperMaxRetries: cfg.PythonScraperMaxRetries,
        PythonScraperBaseDelay: cfg.PythonScraperBaseDelay,
        PythonScraperMaxDelay: cfg.PythonScraperMaxDelay,
        PythonScraperTimeout: cfg.PythonScraperTimeout,
        PythonScraperCbDuration: cfg.PythonScraperCBDuration
    );

    private static PythonQualityThresholdsConfigDto MapQualityThresholds(QualityThresholdsConfiguration cfg) => new(
        SailboatQualityThreshold: cfg.SailboatQualityThreshold,
        GeneralQualityThreshold: cfg.GeneralQualityThreshold,
        BoatListingThreshold: cfg.BoatListingThreshold,
        YachtListingThreshold: cfg.YachtListingThreshold,
        MinConfidenceScore: cfg.MinConfidenceScore,
        ConfidenceValidityThreshold: cfg.ConfidenceValidityThreshold,
        SuccessRateThreshold: cfg.SuccessRateThreshold,
        FieldSuccessRateThreshold: cfg.FieldSuccessRateThreshold,
        ExtractionAutoApprovalThreshold: cfg.ExtractionAutoApprovalThreshold,
        ExtractionReviewThreshold: cfg.ExtractionReviewThreshold,
        ExtractionRejectionThreshold: cfg.ExtractionRejectionThreshold,
        MinimumYear: cfg.MinimumYear,
        MaximumYear: cfg.MaximumYear,
        MinPrice: cfg.MinPrice,
        MaxPrice: cfg.MaxPrice,
        MinLength: cfg.MinLength,
        MaxLength: cfg.MaxLength,
        RequiredFields: cfg.RequiredFields ?? string.Empty
    );

    private static PythonImageProcessingConfigDto MapImageProcessing(ImageProcessingConfiguration cfg) => new(
        StorageType: cfg.StorageType,
        LocalImagePath: cfg.LocalImagePath ?? string.Empty,
        LocalImageUrl: cfg.LocalImageUrl ?? string.Empty,
        ProcessedImagePath: cfg.ProcessedImagePath ?? string.Empty,
        ProcessedImageUrl: cfg.ProcessedImageUrl ?? string.Empty,
        MaxConcurrentUploads: cfg.MaxConcurrentUploads,
        MaxImageSizeBytes: cfg.MaxImageSizeBytes,
        MaxConcurrentProcessing: cfg.MaxConcurrentProcessing,
        ImageQuality: cfg.ImageQuality,
        OutputFormat: cfg.OutputFormat ?? string.Empty,
        WatermarkText: cfg.WatermarkText ?? string.Empty,
        EnableAutoProcessing: cfg.EnableAutoProcessing,
        BackgroundProcessingInterval: cfg.BackgroundProcessingInterval,
        BackgroundBatchSize: cfg.BackgroundBatchSize,
        MaxConcurrentDownloads: cfg.MaxConcurrentDownloads,
        ImageDownloadTimeout: cfg.ImageDownloadTimeout,
        ImageDownloadRetryAttempts: cfg.ImageDownloadRetryAttempts,
        VisionAnalysisModel: cfg.VisionAnalysisModel ?? string.Empty,
        MaxConcurrentVisionAnalysis: cfg.MaxConcurrentVisionAnalysis,
        VisionAnalysisTimeout: cfg.VisionAnalysisTimeout,
        AutoSetPrimaryImage: cfg.AutoSetPrimaryImage,
        AutoReorderImages: cfg.AutoReorderImages,
        MinQualityScore: cfg.MinQualityScore,
        EnableUrlValidation: cfg.EnableUrlValidation,
        UrlValidationTimeout: cfg.UrlValidationTimeout,
        MaxConcurrentValidation: cfg.MaxConcurrentValidation,
        AllowDownloadOnValidationTimeout: cfg.AllowDownloadOnValidationTimeout
    );

    private static PythonScrapingBehaviorConfigDto MapScrapingBehavior(ScrapingBehaviorConfiguration cfg) => new(
        DefaultPageTimeoutMs: cfg.DefaultPageTimeoutMs,
        BoatDataPageTimeoutMs: cfg.BoatDataPageTimeoutMs,
        DiscoveryPageTimeoutMs: cfg.DiscoveryPageTimeoutMs,
        ListingPageTimeoutMs: cfg.ListingPageTimeoutMs,
        ShortPageTimeoutMs: cfg.ShortPageTimeoutMs,
        MinRequestDelayMs: cfg.MinRequestDelayMs,
        MaxRequestDelayMs: cfg.MaxRequestDelayMs,
        PageNavigationDelayMs: cfg.PageNavigationDelayMs,
        ShortDelayMs: cfg.ShortDelayMs,
        DiscoveryDelayMs: cfg.DiscoveryDelayMs,
        TemplateMaxPages: cfg.TemplateMaxPages,
        TemplateMinDelayMs: cfg.TemplateMinDelayMs,
        TemplateMaxDelayMs: cfg.TemplateMaxDelayMs,
        SessionRotationInterval: cfg.SessionRotationInterval,
        DefaultRequestsPerMinute: cfg.DefaultRequestsPerMinute,
        DefaultItemsPerMinute: cfg.DefaultItemsPerMinute,
        DefaultScrapeTimeSeconds: cfg.DefaultScrapeTimeSeconds,
        MinValidYear: cfg.MinValidYear,
        MaxValidLength: cfg.MaxValidLength,
        QualityFlagMissingFieldCount: cfg.QualityFlagMissingFieldCount,
        QualityFlagMinScore: cfg.QualityFlagMinScore,
        MaxConcurrentImageDownloads: cfg.MaxConcurrentImageDownloads,
        MaxImageSizeBytes: cfg.MaxImageSizeBytes
    );

    private static PythonScraperServiceConfigDto MapScraperService(ScraperServiceConfiguration cfg) => new(
        PythonServiceUrl: cfg.PythonServiceUrl ?? string.Empty,
        PythonServicePort: cfg.PythonServicePort,
        DelayBetweenRequests: cfg.DelayBetweenRequests,
        RequestTimeout: cfg.RequestTimeout,
        RetryAttempts: cfg.RetryAttempts,
        MaxPagesPerScraper: cfg.MaxPagesPerScraper,
        MaxDepth: cfg.MaxDepth,
        MaxListingsToProcess: cfg.MaxListingsToProcess,
        ScoreThreshold: cfg.ScoreThreshold,
        RelevanceThreshold: cfg.RelevanceThreshold,
        SimulateUser: cfg.SimulateUser,
        Headless: cfg.Headless,
        RespectRobotsTxt: cfg.RespectRobotsTxt,
        EnableSessionPersistence: cfg.EnableSessionPersistence,
        UserAgent: cfg.UserAgent ?? string.Empty,
        EnableProxies: cfg.EnableProxies,
        ProxyProvider: cfg.ProxyProvider ?? string.Empty,
        ProxyEndpoint: cfg.ProxyEndpoint ?? string.Empty,
        StreamCompressionThresholdBytes: cfg.StreamCompressionThresholdBytes
    );

    private static PythonServiceUrlConfigDto MapServiceUrls(ServiceUrlConfiguration cfg)
    {
        // The Python service runs in Docker and needs the internal URLs.
        // The entity has both internal and external URL fields — we always
        // return the internal (Docker network) URLs because this endpoint
        // serves Python, which is the only consumer.
        return new PythonServiceUrlConfigDto(
            QdrantUrl: cfg.QdrantUrl,
            QdrantEnabled: cfg.QdrantEnabled,
            FlaresolverrUrl: cfg.FlareSolverrUrl,
            FlaresolverrEnabled: cfg.FlareSolverrEnabled,
            RedisUrl: cfg.RedisUrl,
            RedisEnabled: cfg.RedisEnabled,
            BackendUrl: cfg.BackendUrl,
            ConnectionTimeoutSeconds: cfg.ConnectionTimeoutSeconds,
            ReadTimeoutSeconds: cfg.ReadTimeoutSeconds
        );
    }

    private static PythonProxyProviderConfigDto MapProxyProvider(ProxyProviderConfiguration cfg) => new(
        Id: cfg.Id,
        ProviderType: cfg.ProviderType,
        Name: cfg.Name,
        IsEnabled: cfg.IsEnabled,
        Username: cfg.Username ?? string.Empty,
        Password: cfg.Password ?? string.Empty,
        ApiKey: cfg.ApiKey ?? string.Empty,
        ProxyHost: cfg.ProxyHost ?? string.Empty,
        ProxyPort: cfg.ProxyPort,
        Protocol: cfg.Protocol ?? "http",
        Country: cfg.Country ?? string.Empty,
        SessionType: cfg.SessionType ?? "rotating",
        SessionDurationMinutes: cfg.SessionDurationMinutes,
        ProxyUrl: cfg.BuildProxyUrl(),
        MaxRequestsPerMinute: cfg.MaxRequestsPerMinute,
        MaxConcurrentConnections: cfg.MaxConcurrentConnections,
        ConnectionTimeoutSeconds: cfg.ConnectionTimeoutSeconds
    );

    private static PythonToolCallingConfigDto MapToolCalling(ToolCallingConfiguration cfg) => new(
        IsEnabled: cfg.IsEnabled,
        MaxIterations: cfg.MaxIterations,
        MaxToolCallsPerIteration: cfg.MaxToolCallsPerIteration,
        MaxToolResultLength: cfg.MaxToolResultLength,
        VisionMaxTokens: cfg.VisionMaxTokens,
        ToolTimeoutSeconds: cfg.ToolTimeoutSeconds,
        RateLimitDelayMs: cfg.RateLimitDelayMs,
        MaxResultsPerTool: cfg.MaxResultsPerTool);

    private static PythonSystemSettingsConfigDto MapSystemSettings(SystemSettings cfg) => new(
        Id: cfg.Id,
        ApplicationName: cfg.ApplicationName ?? "SailNexus",
        Environment: cfg.Environment ?? "Development",
        Timezone: cfg.Timezone ?? "UTC",
        MaxConcurrentScrapers: cfg.MaxConcurrentScrapers,
        DefaultTimeout: cfg.DefaultTimeout,
        RetryAttempts: cfg.RetryAttempts,
        EnableLogging: cfg.EnableLogging,
        LogLevel: cfg.LogLevel ?? "Information",
        LoadBalancingStrategy: cfg.LoadBalancingStrategy.ToString(),
        MinDelayBetweenScrapersSeconds: cfg.MinDelayBetweenScrapersSeconds
    );

    // ── Extraction set mapping ──────────────────────────────────────────

    private async Task<PythonExtractionSet> BuildExtractionSetAsync(CancellationToken ct)
    {
        // Sequential queries on the shared scoped DbContext. Each query is
        // small and fast; the total time is still under a second.
        var contentTypes = await _context.ContentTypes
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        var truncationPolicies = await _context.TruncationPolicies
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var promptTemplates = await _context.PromptTemplates
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var extractionTemplates = await _context.ExtractionTemplates
            .AsNoTracking()
            .Where(t => t.IsActive)
            .Include(t => t.FieldSchemas.OrderBy(f => f.DisplayOrder))
            .Include(t => t.CleaningRules.Where(r => r.IsActive).OrderBy(r => r.Priority))
            .AsSplitQuery()
            .OrderBy(t => t.Id)
            .ToListAsync(ct);

        var enumGroups = await _context.EnumMappingGroups
            .AsNoTracking()
            .Include(g => g.Mappings)
            .OrderBy(g => g.Id)
            .ToListAsync(ct);

        var globalCleaningRules = await _context.CleaningRules
            .AsNoTracking()
            .Where(r => r.IsActive && r.ExtractionTemplateId == null)
            .OrderBy(r => r.Priority)
            .ToListAsync(ct);

        var siteProfiles = await _context.SiteProfiles
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        return new PythonExtractionSet(
            ContentTypes: contentTypes.Select(MapContentType).ToList(),
            TruncationPolicies: truncationPolicies.Select(MapTruncationPolicy).ToList(),
            PromptTemplates: promptTemplates.Select(MapPromptTemplate).ToList(),
            ExtractionTemplates: extractionTemplates.Select(MapExtractionTemplate).ToList(),
            EnumMappingGroups: enumGroups.Select(MapEnumMappingGroup).ToList(),
            GlobalCleaningRules: globalCleaningRules.Select(MapCleaningRule).ToList(),
            SiteProfiles: siteProfiles.Select(MapSiteProfile).ToList());
    }

    private static PythonContentTypeDto MapContentType(ContentType ct) => new(
        Id: ct.Id,
        Name: ct.Name,
        Description: ct.Description);

    private static PythonTruncationPolicyDto MapTruncationPolicy(TruncationPolicy p) => new(
        Id: p.Id,
        Name: p.Name,
        Description: p.Description,
        PreserveBeginning: p.PreserveBeginning,
        PreserveEnding: p.PreserveEnding,
        BeginningRatio: p.BeginningRatio,
        EndingRatio: p.EndingRatio,
        SafetyMarginTokens: p.SafetyMarginTokens,
        TruncationMarker: p.TruncationMarker);

    private static PythonPromptTemplateDto MapPromptTemplate(PromptTemplate p) => new(
        Id: p.Id,
        Name: p.Name,
        Description: p.Description,
        ContentTypeId: p.ContentTypeId,
        SystemPrompt: p.SystemPrompt,
        UserPromptTemplate: p.UserPromptTemplate,
        SchemaText: p.SchemaText,
        MeasuredOverheadTokens: p.MeasuredOverheadTokens,
        IsActive: p.IsActive);

    private static PythonExtractionTemplateDto MapExtractionTemplate(ExtractionTemplate t) => new(
        Id: t.Id,
        Key: t.Key,
        DisplayName: t.DisplayName,
        Description: t.Description,
        ContentTypeId: t.ContentTypeId,
        PromptTemplateId: t.PromptTemplateId,
        TruncationPolicyId: t.TruncationPolicyId,
        QualityWeightsJson: t.QualityWeightsJson,
        QualityThresholdsJson: t.QualityThresholdsJson,
        IsActive: t.IsActive,
        FieldSchemas: t.FieldSchemas.Select(MapFieldSchema).ToList(),
        CleaningRules: t.CleaningRules.Select(MapCleaningRule).ToList());

    private static PythonFieldSchemaDto MapFieldSchema(FieldSchema f) => new(
        Id: f.Id,
        FieldName: f.FieldName,
        DataType: f.DataType,
        Required: f.Required,
        Description: f.Description,
        MinValue: f.MinValue,
        MaxValue: f.MaxValue,
        EnumMappingGroupId: f.EnumMappingGroupId,
        AliasesJson: f.AliasesJson,
        DisplayOrder: f.DisplayOrder);

    private static PythonEnumMappingGroupDto MapEnumMappingGroup(EnumMappingGroup g) => new(
        Id: g.Id,
        Name: g.Name,
        Description: g.Description,
        CanonicalValuesJson: g.CanonicalValuesJson,
        Mappings: g.Mappings.Select(MapEnumMapping).ToList());

    private static PythonEnumMappingDto MapEnumMapping(EnumMapping m) => new(
        Id: m.Id,
        RawValue: m.RawValue,
        CanonicalValue: m.CanonicalValue,
        Confidence: m.Confidence);

    private static PythonCleaningRuleDto MapCleaningRule(CleaningRule r) => new(
        Id: r.Id,
        Name: r.Name,
        Description: r.Description,
        Pattern: r.Pattern,
        PatternType: r.PatternType,
        Action: r.Action,
        ReplacementText: r.ReplacementText,
        Priority: r.Priority,
        ExtractionTemplateId: r.ExtractionTemplateId,
        IsActive: r.IsActive);

    private static PythonSiteProfileDto MapSiteProfile(SiteProfile p) => new(
        Id: p.Id,
        Domain: p.Domain,
        Description: p.Description,
        ExtractionTemplateId: p.ExtractionTemplateId,
        OverridePromptTemplateId: p.OverridePromptTemplateId,
        OverrideCleaningRuleIdsJson: p.OverrideCleaningRuleIdsJson,
        OverrideLlmConfigJson: p.OverrideLlmConfigJson,
        PreExtractionHook: p.PreExtractionHook,
        ContentSelectorOverride: p.ContentSelectorOverride,
        IsActive: p.IsActive);

    // ── Helpers ─────────────────────────────────────────────────────────

    private static IReadOnlyDictionary<string, T> ParseJsonDict<T>(string? json, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, T>();
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, T>>(json);
            return parsed ?? new Dictionary<string, T>();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"AntiBotConfiguration.{fieldName} contains malformed JSON: {ex.Message}. " +
                "Fix the row directly in the database or via the admin UI.",
                ex);
        }
    }

    private static IReadOnlyDictionary<string, Dictionary<string, object>> ParseDomainProxyRequirements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, Dictionary<string, object>>();
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, object>>>(json);
            return parsed ?? new Dictionary<string, Dictionary<string, object>>();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"AntiBotConfiguration.DomainProxyRequirementsJson contains malformed JSON: {ex.Message}. " +
                "Fix the row directly in the database or via the admin UI.",
                ex);
        }
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> BuildEnumMapping()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, int>>();

        var enumTypes = typeof(LlmServerHealthStatus).Assembly
            .GetTypes()
            .Where(t => t.IsEnum && t.Namespace != null
                && (t.Namespace.StartsWith("SailNexus.Models.Enums", StringComparison.Ordinal)
                    || t.Namespace.StartsWith("SailNexus.Models.Configuration", StringComparison.Ordinal)));

        foreach (var enumType in enumTypes)
        {
            var values = new Dictionary<string, int>();
            foreach (var name in Enum.GetNames(enumType))
            {
                var value = Enum.Parse(enumType, name);
                values[name] = Convert.ToInt32(value);
            }
            result[enumType.Name] = values;
        }

        return result;
    }
}
