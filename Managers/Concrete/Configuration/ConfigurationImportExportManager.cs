using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Behavior-preserving lift of <c>ConfigurationManager.Export.cs</c> +
/// <c>ConfigurationManager.Import.cs</c> out of the partial-class god as
/// part of T-0688 (Wave F sub-slice 2 — Config family). Pulls each
/// section through its own narrow manager so the import path goes through
/// the same validation + Python reload fan-out as a one-section admin
/// edit, and so this class doesn't have to mirror the per-section
/// CRUD code.
///
/// <para><b>Section coverage (W10-9 audit, 2026-05)</b> — the seven sections
/// listed in <see cref="ExportConfigurationAsync"/> intentionally cover the
/// "tunable platform behavior" surface. The following config-adjacent
/// tables are deliberately <i>not</i> in this round-trip:</para>
/// <list type="bullet">
///   <item>
///     <c>AntiBotConfiguration</c>, <c>ScrapingBehaviorConfiguration</c>,
///     <c>ToolCallingConfiguration</c>, <c>ProxyProviderConfiguration</c> —
///     site-fingerprinted tuning that's risky to move between environments
///     (a CAPTCHA strategy tuned to a prod IP rotation will misbehave on
///     dev). Each ships its own admin UI; cross-env migration is by hand,
///     not by file.
///   </item>
///   <item>
///     <c>ScheduleConfiguration</c> + per-scraper schedules — environment-
///     specific (test envs run small cohorts, prod runs the full schedule).
///     Importing prod schedules into dev would stampede the worker.
///   </item>
///   <item>
///     <c>ScraperConfiguration</c> rows — content, not configuration;
///     reseeded via <c>AdminDatabaseController.ReseedBoats</c>.
///   </item>
///   <item>
///     LLM telemetry tables (<c>LlmServerHealthLog</c>,
///     <c>LlmRequestLog</c>, <c>LlmUsageRecord</c>) — runtime audit data,
///     not configuration; not portable.
///   </item>
///   <item>
///     LLM topology (<c>LlmServer</c>, <c>LlmModelRoute</c>,
///     <c>LlmServerModel</c>, <c>LlmProvider</c>) — environment-bound
///     (URLs, API keys, container IDs). Provisioned by
///     <c>ManagedLlmOrchestrator</c> per env, not migrated by export.
///   </item>
/// </list>
/// </summary>
public sealed class ConfigurationImportExportManager : IConfigurationImportExportManager
{
    private readonly ILlmConfigurationManager _llmConfig;
    private readonly IServiceUrlConfigurationManager _serviceUrl;
    private readonly IScraperServiceConfigurationManager _scraperService;
    private readonly IImageProcessingConfigurationManager _imageProcessing;
    private readonly IReliabilityConfigurationManager _reliability;
    private readonly ISystemSettingsManager _systemSettings;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<ConfigurationImportExportManager> _logger;

    public ConfigurationImportExportManager(
        ILlmConfigurationManager llmConfig,
        IServiceUrlConfigurationManager serviceUrl,
        IScraperServiceConfigurationManager scraperService,
        IImageProcessingConfigurationManager imageProcessing,
        IReliabilityConfigurationManager reliability,
        ISystemSettingsManager systemSettings,
        IDatabaseConfigurationProvider configProvider,
        ILogger<ConfigurationImportExportManager> logger)
    {
        _llmConfig = llmConfig;
        _serviceUrl = serviceUrl;
        _scraperService = scraperService;
        _imageProcessing = imageProcessing;
        _reliability = reliability;
        _systemSettings = systemSettings;
        _configProvider = configProvider;
        _logger = logger;
    }

    public async Task<ConfigurationExportDto> ExportConfigurationAsync(List<string>? sectionsToExport = null, bool includeMetadata = true, CancellationToken cancellationToken = default)
    {
        var export = new ConfigurationExportDto();

        // Determine which sections to export
        var sections = sectionsToExport ?? new List<string>
        {
            "SystemSettings",
            "LlmConfiguration",
            "ServiceUrlConfiguration",
            "ScraperServiceConfiguration",
            "ImageProcessingConfiguration",
            "QualityThresholdsConfiguration",
            "ResilienceConfiguration"
        };

        // Add metadata
        if (includeMetadata)
        {
            export.Version = "1.0";
            export.ExportedAt = DateTime.UtcNow;
            export.SourceApplication = "SailNexus";

            var systemSettings = await _systemSettings.GetSystemSettingsAsync(cancellationToken);
            export.SourceEnvironment = systemSettings.Environment;
        }

        // Export each requested section
        if (sections.Contains("SystemSettings", StringComparer.OrdinalIgnoreCase))
        {
            var settings = await _systemSettings.GetSystemSettingsAsync(cancellationToken);
            export.SystemSettings = new SystemSettingsExportDto
            {
                ApplicationName = settings.ApplicationName,
                Environment = settings.Environment,
                Timezone = settings.Timezone,
                MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
                DefaultTimeout = settings.DefaultTimeout,
                RetryAttempts = settings.RetryAttempts,
                EnableLogging = settings.EnableLogging,
                LogLevel = settings.LogLevel,
                LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
                MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds
            };
        }

        if (sections.Contains("LlmConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _llmConfig.GetLlmConfigurationAsync(cancellationToken);
            export.LlmConfiguration = new LlmConfigurationExportDto
            {
                ModelName = config.ModelName,
                VisionModelName = config.VisionModelName,
                VisionEnabled = config.VisionEnabled,
                EmbeddingModelName = config.EmbeddingModelName,
                EmbeddingEnabled = config.EmbeddingEnabled,
                EmbeddingDimension = config.EmbeddingDimension,
                EmbeddingTimeoutSeconds = config.EmbeddingTimeoutSeconds,
                MaxTokens = config.MaxTokens,
                Temperature = config.Temperature,
                ContextWindowSize = config.ContextWindowSize,
                NumPredict = config.NumPredict,
                MaxContentTokens = config.MaxContentTokens,
                TimeoutSeconds = config.TimeoutSeconds,
                ConditionAnalysisTimeoutSeconds = config.ConditionAnalysisTimeoutSeconds,
                MarketPredictionTimeoutSeconds = config.MarketPredictionTimeoutSeconds,
                MarketContextTimeoutSeconds = config.MarketContextTimeoutSeconds,
                NegotiationStrategyTimeoutSeconds = config.NegotiationStrategyTimeoutSeconds,
                AuthenticityCheckTimeoutSeconds = config.AuthenticityCheckTimeoutSeconds,
                NaturalLanguageSearchTimeoutSeconds = config.NaturalLanguageSearchTimeoutSeconds,
                DataExtractionTimeoutSeconds = config.DataExtractionTimeoutSeconds,
                SailboatDataExtractionTimeoutSeconds = config.SailboatDataExtractionTimeoutSeconds,
                EnrichmentTotalTimeoutSeconds = config.EnrichmentTotalTimeoutSeconds,
                BoatResearchTimeoutSeconds = config.BoatResearchTimeoutSeconds,
                TextGenerationTimeoutSeconds = config.TextGenerationTimeoutSeconds,
                SemanticRecommendationsTimeoutSeconds = config.SemanticRecommendationsTimeoutSeconds,
                SemanticSearchTimeoutSeconds = config.SemanticSearchTimeoutSeconds,
                SemanticInvestmentAnalysisTimeoutSeconds = config.SemanticInvestmentAnalysisTimeoutSeconds,
                SemanticTrackingTimeoutSeconds = config.SemanticTrackingTimeoutSeconds,
                TopK = config.TopK,
                TopP = config.TopP,
                IsEnabled = config.IsEnabled,
                AutoDownloadModels = config.AutoDownloadModels,
                EnableCloudFallback = config.EnableCloudFallback,
                EnableCostTracking = config.EnableCostTracking,
                EnableLlmUrlRanking = config.EnableLlmUrlRanking,
                MaxLlmUrlRankingCallsPerRun = config.MaxLlmUrlRankingCallsPerRun,
                MaxLlmUrlRankingCallsPerDomain = config.MaxLlmUrlRankingCallsPerDomain,
                LlmUrlRankingBatchSize = config.LlmUrlRankingBatchSize,
                UrlPatternCacheMinConfidence = config.UrlPatternCacheMinConfidence,
                UrlPatternCacheMinSupport = config.UrlPatternCacheMinSupport,
                UrlPatternStalenessDays = config.UrlPatternStalenessDays,
                EnableUrlEmbeddingFastPath = config.EnableUrlEmbeddingFastPath
            };
        }

        if (sections.Contains("ServiceUrlConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _serviceUrl.GetServiceUrlConfigurationAsync(cancellationToken);
            // W1-10: redact userinfo (creds embedded as user:pass@host) from
            // every URI field on export. The DB row may carry production
            // credentials in RedisUrl/QdrantUrl; the export is a downloadable
            // JSON that any admin can request. Import paths still accept full
            // URLs — redaction is one-way, export-only.
            export.ServiceUrlConfiguration = new ServiceUrlConfigurationExportDto
            {
                QdrantUrl = RedactUriUserinfo(config.QdrantUrl),
                FlareSolverrUrl = RedactUriUserinfo(config.FlareSolverrUrl),
                BackendUrl = RedactUriUserinfo(config.BackendUrl),
                RedisUrl = RedactUriUserinfo(config.RedisUrl),
                QdrantUrlExternal = RedactUriUserinfo(config.QdrantUrlExternal),
                FlareSolverrUrlExternal = RedactUriUserinfo(config.FlareSolverrUrlExternal),
                RedisUrlExternal = RedactUriUserinfo(config.RedisUrlExternal),
                QdrantEnabled = config.QdrantEnabled,
                RedisEnabled = config.RedisEnabled,
                FlareSolverrEnabled = config.FlareSolverrEnabled,
                ConnectionTimeoutSeconds = config.ConnectionTimeoutSeconds,
                ReadTimeoutSeconds = config.ReadTimeoutSeconds
            };
        }

        if (sections.Contains("ScraperServiceConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _scraperService.GetScraperServiceConfigurationAsync(cancellationToken);
            export.ScraperServiceConfiguration = new ScraperServiceConfigurationExportDto
            {
                PythonServiceUrl = RedactUriUserinfo(config.PythonServiceUrl),
                PythonServicePort = config.PythonServicePort,
                DelayBetweenRequests = config.DelayBetweenRequests,
                RequestTimeout = config.RequestTimeout,
                RetryAttempts = config.RetryAttempts,
                MaxPagesPerScraper = config.MaxPagesPerScraper,
                MaxDepth = config.MaxDepth,
                MaxListingsToProcess = config.MaxListingsToProcess,
                ScoreThreshold = config.ScoreThreshold,
                RelevanceThreshold = config.RelevanceThreshold,
                SimulateUser = config.SimulateUser,
                Headless = config.Headless,
                RespectRobotsTxt = config.RespectRobotsTxt,
                EnableSessionPersistence = config.EnableSessionPersistence,
                UserAgent = config.UserAgent,
                EnableProxies = config.EnableProxies,
                ProxyProvider = config.ProxyProvider,
                ProxyEndpoint = config.ProxyEndpoint,
                StreamCompressionThresholdBytes = config.StreamCompressionThresholdBytes
            };
        }

        if (sections.Contains("ImageProcessingConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _imageProcessing.GetImageProcessingConfigurationAsync(cancellationToken);
            export.ImageProcessingConfiguration = new ImageProcessingConfigurationExportDto
            {
                StorageType = config.StorageType,
                LocalImagePath = config.LocalImagePath,
                LocalImageUrl = config.LocalImageUrl,
                ProcessedImagePath = config.ProcessedImagePath,
                ProcessedImageUrl = config.ProcessedImageUrl,
                CdnBaseUrl = config.CdnBaseUrl,
                AzureContainerName = config.AzureContainerName,
                AwsRegion = config.AwsRegion,
                AwsBucketName = config.AwsBucketName,
                GcsProjectId = config.GcsProjectId,
                GcsBucketName = config.GcsBucketName,
                MaxConcurrentUploads = config.MaxConcurrentUploads,
                MaxImageSizeBytes = config.MaxImageSizeBytes,
                MaxConcurrentProcessing = config.MaxConcurrentProcessing,
                ImageQuality = config.ImageQuality,
                OutputFormat = config.OutputFormat,
                WatermarkText = config.WatermarkText,
                EnableAutoProcessing = config.EnableAutoProcessing,
                BackgroundProcessingInterval = config.BackgroundProcessingInterval,
                BackgroundBatchSize = config.BackgroundBatchSize,
                MaxConcurrentDownloads = config.MaxConcurrentDownloads,
                ImageDownloadTimeout = config.ImageDownloadTimeout,
                ImageDownloadRetryAttempts = config.ImageDownloadRetryAttempts,
                EnableUrlValidation = config.EnableUrlValidation,
                UrlValidationTimeout = config.UrlValidationTimeout,
                MaxConcurrentValidation = config.MaxConcurrentValidation,
                AllowDownloadOnValidationTimeout = config.AllowDownloadOnValidationTimeout,
                VisionAnalysisModel = config.VisionAnalysisModel,
                MaxConcurrentVisionAnalysis = config.MaxConcurrentVisionAnalysis,
                VisionAnalysisTimeout = config.VisionAnalysisTimeout,
                AutoSetPrimaryImage = config.AutoSetPrimaryImage,
                AutoReorderImages = config.AutoReorderImages,
                MinQualityScore = config.MinQualityScore
            };
        }

        if (sections.Contains("QualityThresholdsConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _reliability.GetQualityThresholdsConfigurationAsync(cancellationToken);
            export.QualityThresholdsConfiguration = new QualityThresholdsConfigurationExportDto
            {
                SailboatQualityThreshold = config.SailboatQualityThreshold,
                GeneralQualityThreshold = config.GeneralQualityThreshold,
                BoatListingThreshold = config.BoatListingThreshold,
                YachtListingThreshold = config.YachtListingThreshold,
                MinConfidenceScore = config.MinConfidenceScore,
                ConfidenceValidityThreshold = config.ConfidenceValidityThreshold,
                SuccessRateThreshold = config.SuccessRateThreshold,
                FieldSuccessRateThreshold = config.FieldSuccessRateThreshold,
                MinimumYear = config.MinimumYear,
                MaximumYear = config.MaximumYear,
                ExtractionAutoApprovalThreshold = config.ExtractionAutoApprovalThreshold,
                ExtractionReviewThreshold = config.ExtractionReviewThreshold,
                ExtractionRejectionThreshold = config.ExtractionRejectionThreshold,
                MinPrice = config.MinPrice,
                MaxPrice = config.MaxPrice,
                MinLength = config.MinLength,
                MaxLength = config.MaxLength,
                RequiredFields = config.RequiredFields
            };
        }

        if (sections.Contains("ResilienceConfiguration", StringComparer.OrdinalIgnoreCase))
        {
            var config = await _reliability.GetResilienceConfigurationAsync(cancellationToken);
            export.ResilienceConfiguration = new ResilienceConfigurationExportDto
            {
                MaxRetries = config.MaxRetries,
                BaseDelaySeconds = config.BaseDelaySeconds,
                MaxDelaySeconds = config.MaxDelaySeconds,
                TimeoutSeconds = config.TimeoutSeconds,
                CircuitBreakerFailureThreshold = config.CircuitBreakerFailureThreshold,
                CircuitBreakerDurationSeconds = config.CircuitBreakerDurationSeconds,
                EnableCircuitBreaker = config.EnableCircuitBreaker,
                BulkheadMaxParallelization = config.BulkheadMaxParallelization,
                BulkheadMaxQueuingActions = config.BulkheadMaxQueuingActions,
                PythonScraperMaxRetries = config.PythonScraperMaxRetries,
                PythonScraperBaseDelay = config.PythonScraperBaseDelay,
                PythonScraperMaxDelay = config.PythonScraperMaxDelay,
                PythonScraperTimeout = config.PythonScraperTimeout,
                PythonScraperCBDuration = config.PythonScraperCBDuration
            };
        }

        _logger.LogInformation("Configuration exported with {SectionCount} sections", sections.Count);
        return export;
    }

    public async Task<ConfigurationImportResult> ImportConfigurationAsync(ConfigurationExportDto import, bool validateOnly = false, List<string>? sectionsToImport = null, CancellationToken cancellationToken = default)
    {
        var result = new ConfigurationImportResult();

        // First, validate the import
        var validation = await ValidateConfigurationImportAsync(import, cancellationToken);
        result.ValidationErrors = validation.ValidationErrors;
        result.Warnings = validation.Warnings;

        if (validation.ValidationErrors.Any())
        {
            result.Success = false;
            result.Message = $"Validation failed with {validation.ValidationErrors.Count} error(s).";
            return result;
        }

        if (validateOnly)
        {
            result.Success = true;
            result.Message = "Validation successful. No changes applied (validate only mode).";
            return result;
        }

        // Determine which sections to import
        var sections = sectionsToImport ?? new List<string>
        {
            "SystemSettings",
            "LlmConfiguration",
            "ServiceUrlConfiguration",
            "ScraperServiceConfiguration",
            "ImageProcessingConfiguration",
            "QualityThresholdsConfiguration",
            "ResilienceConfiguration"
        };

        var changedCount = 0;

        try
        {
            // Import each requested section
            if (sections.Contains("SystemSettings", StringComparer.OrdinalIgnoreCase) && import.SystemSettings != null)
            {
                await ImportSystemSettingsAsync(import.SystemSettings, cancellationToken);
                result.ImportedSections.Add("SystemSettings");
                changedCount++;
            }
            else if (sections.Contains("SystemSettings", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("SystemSettings (no data)");
            }

            if (sections.Contains("LlmConfiguration", StringComparer.OrdinalIgnoreCase) && import.LlmConfiguration != null)
            {
                await ImportLlmConfigurationAsync(import.LlmConfiguration, cancellationToken);
                result.ImportedSections.Add("LlmConfiguration");
                changedCount++;
            }
            else if (sections.Contains("LlmConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("LlmConfiguration (no data)");
            }

            if (sections.Contains("ServiceUrlConfiguration", StringComparer.OrdinalIgnoreCase) && import.ServiceUrlConfiguration != null)
            {
                await ImportServiceUrlConfigurationAsync(import.ServiceUrlConfiguration, cancellationToken);
                result.ImportedSections.Add("ServiceUrlConfiguration");
                changedCount++;
            }
            else if (sections.Contains("ServiceUrlConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("ServiceUrlConfiguration (no data)");
            }

            if (sections.Contains("ScraperServiceConfiguration", StringComparer.OrdinalIgnoreCase) && import.ScraperServiceConfiguration != null)
            {
                await ImportScraperServiceConfigurationAsync(import.ScraperServiceConfiguration, cancellationToken);
                result.ImportedSections.Add("ScraperServiceConfiguration");
                changedCount++;
            }
            else if (sections.Contains("ScraperServiceConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("ScraperServiceConfiguration (no data)");
            }

            if (sections.Contains("ImageProcessingConfiguration", StringComparer.OrdinalIgnoreCase) && import.ImageProcessingConfiguration != null)
            {
                await ImportImageProcessingConfigurationAsync(import.ImageProcessingConfiguration, cancellationToken);
                result.ImportedSections.Add("ImageProcessingConfiguration");
                changedCount++;
            }
            else if (sections.Contains("ImageProcessingConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("ImageProcessingConfiguration (no data)");
            }

            if (sections.Contains("QualityThresholdsConfiguration", StringComparer.OrdinalIgnoreCase) && import.QualityThresholdsConfiguration != null)
            {
                await ImportQualityThresholdsConfigurationAsync(import.QualityThresholdsConfiguration, cancellationToken);
                result.ImportedSections.Add("QualityThresholdsConfiguration");
                changedCount++;
            }
            else if (sections.Contains("QualityThresholdsConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("QualityThresholdsConfiguration (no data)");
            }

            if (sections.Contains("ResilienceConfiguration", StringComparer.OrdinalIgnoreCase) && import.ResilienceConfiguration != null)
            {
                await ImportResilienceConfigurationAsync(import.ResilienceConfiguration, cancellationToken);
                result.ImportedSections.Add("ResilienceConfiguration");
                changedCount++;
            }
            else if (sections.Contains("ResilienceConfiguration", StringComparer.OrdinalIgnoreCase))
            {
                result.SkippedSections.Add("ResilienceConfiguration (no data)");
            }

            // Invalidate cache after import
            _configProvider.InvalidateCache();

            result.Success = true;
            result.ChangedSettingsCount = changedCount;
            result.Message = $"Successfully imported {result.ImportedSections.Count} section(s).";

            _logger.LogInformation("Configuration imported successfully: {ImportedSections}", string.Join(", ", result.ImportedSections));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error importing configuration");
            result.Success = false;
            result.Message = $"Import failed: {ex.Message}";
        }

        return result;
    }

    public async Task<ConfigurationImportResult> ValidateConfigurationImportAsync(ConfigurationExportDto import, CancellationToken cancellationToken = default)
    {
        var result = new ConfigurationImportResult { Success = true };

        // Validate version
        if (string.IsNullOrEmpty(import.Version))
        {
            result.Warnings.Add("No version specified in import. Assuming compatible version.");
        }
        else if (import.Version != "1.0")
        {
            result.Warnings.Add($"Import version {import.Version} may not be fully compatible with current version 1.0.");
        }

        // Validate System Settings
        if (import.SystemSettings != null)
        {
            if (import.SystemSettings.MaxConcurrentScrapers < 1 || import.SystemSettings.MaxConcurrentScrapers > 50)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "SystemSettings",
                    Field = "MaxConcurrentScrapers",
                    Error = "Must be between 1 and 50.",
                    ProvidedValue = import.SystemSettings.MaxConcurrentScrapers.ToString()
                });
            }

            if (import.SystemSettings.DefaultTimeout < 1 || import.SystemSettings.DefaultTimeout > 3600)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "SystemSettings",
                    Field = "DefaultTimeout",
                    Error = "Must be between 1 and 3600 seconds.",
                    ProvidedValue = import.SystemSettings.DefaultTimeout.ToString()
                });
            }

            var validLogLevels = new[] { "Trace", "Debug", "Information", "Warning", "Error", "Critical" };
            if (!validLogLevels.Contains(import.SystemSettings.LogLevel, StringComparer.OrdinalIgnoreCase))
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "SystemSettings",
                    Field = "LogLevel",
                    Error = $"Must be one of: {string.Join(", ", validLogLevels)}",
                    ProvidedValue = import.SystemSettings.LogLevel
                });
            }

            var validStrategies = new[] { "RoundRobin", "WeightedRandom", "LeastRecentlyUsed", "Priority" };
            if (!validStrategies.Contains(import.SystemSettings.LoadBalancingStrategy, StringComparer.OrdinalIgnoreCase))
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "SystemSettings",
                    Field = "LoadBalancingStrategy",
                    Error = $"Must be one of: {string.Join(", ", validStrategies)}",
                    ProvidedValue = import.SystemSettings.LoadBalancingStrategy
                });
            }
        }

        // Validate LLM Configuration
        if (import.LlmConfiguration != null)
        {
            if (import.LlmConfiguration.Temperature < 0 || import.LlmConfiguration.Temperature > 2)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "LlmConfiguration",
                    Field = "Temperature",
                    Error = "Must be between 0 and 2.",
                    ProvidedValue = import.LlmConfiguration.Temperature.ToString()
                });
            }

            if (import.LlmConfiguration.MaxTokens < 1 || import.LlmConfiguration.MaxTokens > 200000)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "LlmConfiguration",
                    Field = "MaxTokens",
                    Error = "Must be between 1 and 200000.",
                    ProvidedValue = import.LlmConfiguration.MaxTokens.ToString()
                });
            }

            if (import.LlmConfiguration.EmbeddingDimension < 1 || import.LlmConfiguration.EmbeddingDimension > 4096)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "LlmConfiguration",
                    Field = "EmbeddingDimension",
                    Error = "Must be between 1 and 4096.",
                    ProvidedValue = import.LlmConfiguration.EmbeddingDimension.ToString()
                });
            }
        }

        // Validate Scraper Service Configuration
        if (import.ScraperServiceConfiguration != null)
        {
            if (import.ScraperServiceConfiguration.DelayBetweenRequests < 0 || import.ScraperServiceConfiguration.DelayBetweenRequests > 60000)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "ScraperServiceConfiguration",
                    Field = "DelayBetweenRequests",
                    Error = "Must be between 0 and 60000 milliseconds.",
                    ProvidedValue = import.ScraperServiceConfiguration.DelayBetweenRequests.ToString()
                });
            }
        }

        // Validate Image Processing Configuration
        if (import.ImageProcessingConfiguration != null)
        {
            var validStorageTypes = new[] { "Local", "Azure", "S3", "GCS" };
            if (!validStorageTypes.Contains(import.ImageProcessingConfiguration.StorageType, StringComparer.OrdinalIgnoreCase))
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "ImageProcessingConfiguration",
                    Field = "StorageType",
                    Error = $"Must be one of: {string.Join(", ", validStorageTypes)}",
                    ProvidedValue = import.ImageProcessingConfiguration.StorageType
                });
            }

            if (import.ImageProcessingConfiguration.ImageQuality < 1 || import.ImageProcessingConfiguration.ImageQuality > 100)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "ImageProcessingConfiguration",
                    Field = "ImageQuality",
                    Error = "Must be between 1 and 100.",
                    ProvidedValue = import.ImageProcessingConfiguration.ImageQuality.ToString()
                });
            }
        }

        // Validate Quality Thresholds Configuration
        if (import.QualityThresholdsConfiguration != null)
        {
            if (import.QualityThresholdsConfiguration.MinimumYear < 1800 || import.QualityThresholdsConfiguration.MinimumYear > 2100)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "QualityThresholdsConfiguration",
                    Field = "MinimumYear",
                    Error = "Must be between 1800 and 2100.",
                    ProvidedValue = import.QualityThresholdsConfiguration.MinimumYear.ToString()
                });
            }

            if (import.QualityThresholdsConfiguration.MaximumYear < import.QualityThresholdsConfiguration.MinimumYear)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "QualityThresholdsConfiguration",
                    Field = "MaximumYear",
                    Error = "Must be greater than or equal to MinimumYear.",
                    ProvidedValue = import.QualityThresholdsConfiguration.MaximumYear.ToString()
                });
            }
        }

        // Validate Resilience Configuration
        if (import.ResilienceConfiguration != null)
        {
            if (import.ResilienceConfiguration.MaxRetries < 0 || import.ResilienceConfiguration.MaxRetries > 100)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "ResilienceConfiguration",
                    Field = "MaxRetries",
                    Error = "Must be between 0 and 100.",
                    ProvidedValue = import.ResilienceConfiguration.MaxRetries.ToString()
                });
            }

            if (import.ResilienceConfiguration.CircuitBreakerFailureThreshold < 1 || import.ResilienceConfiguration.CircuitBreakerFailureThreshold > 100)
            {
                result.ValidationErrors.Add(new ConfigurationValidationError
                {
                    Section = "ResilienceConfiguration",
                    Field = "CircuitBreakerFailureThreshold",
                    Error = "Must be between 1 and 100.",
                    ProvidedValue = import.ResilienceConfiguration.CircuitBreakerFailureThreshold.ToString()
                });
            }
        }

        result.Success = !result.ValidationErrors.Any();
        return await Task.FromResult(result);
    }

    private async Task ImportSystemSettingsAsync(SystemSettingsExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateSystemSettingsRequest
        {
            ApplicationName = dto.ApplicationName,
            Environment = dto.Environment,
            Timezone = dto.Timezone,
            MaxConcurrentScrapers = dto.MaxConcurrentScrapers,
            DefaultTimeout = dto.DefaultTimeout,
            RetryAttempts = dto.RetryAttempts,
            EnableLogging = dto.EnableLogging,
            LogLevel = dto.LogLevel,
            LoadBalancingStrategy = dto.LoadBalancingStrategy,
            MinDelayBetweenScrapersSeconds = dto.MinDelayBetweenScrapersSeconds
        };
        await _systemSettings.UpdateSystemSettingsAsync(request, cancellationToken: cancellationToken);
    }

    private async Task ImportLlmConfigurationAsync(LlmConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateLlmConfigurationRequest
        {
            // Model names are derived from routing chains, not set directly
            VisionEnabled = dto.VisionEnabled,
            EmbeddingEnabled = dto.EmbeddingEnabled,
            EmbeddingDimension = dto.EmbeddingDimension,
            EmbeddingTimeoutSeconds = dto.EmbeddingTimeoutSeconds,
            MaxTokens = dto.MaxTokens,
            Temperature = dto.Temperature,
            ContextWindowSize = dto.ContextWindowSize,
            NumPredict = dto.NumPredict,
            MaxContentTokens = dto.MaxContentTokens,
            TimeoutSeconds = dto.TimeoutSeconds,
            ConditionAnalysisTimeoutSeconds = dto.ConditionAnalysisTimeoutSeconds,
            MarketPredictionTimeoutSeconds = dto.MarketPredictionTimeoutSeconds,
            MarketContextTimeoutSeconds = dto.MarketContextTimeoutSeconds,
            NegotiationStrategyTimeoutSeconds = dto.NegotiationStrategyTimeoutSeconds,
            AuthenticityCheckTimeoutSeconds = dto.AuthenticityCheckTimeoutSeconds,
            NaturalLanguageSearchTimeoutSeconds = dto.NaturalLanguageSearchTimeoutSeconds,
            DataExtractionTimeoutSeconds = dto.DataExtractionTimeoutSeconds,
            SailboatDataExtractionTimeoutSeconds = dto.SailboatDataExtractionTimeoutSeconds,
            EnrichmentTotalTimeoutSeconds = dto.EnrichmentTotalTimeoutSeconds,
            BoatResearchTimeoutSeconds = dto.BoatResearchTimeoutSeconds,
            TextGenerationTimeoutSeconds = dto.TextGenerationTimeoutSeconds,
            SemanticRecommendationsTimeoutSeconds = dto.SemanticRecommendationsTimeoutSeconds,
            SemanticSearchTimeoutSeconds = dto.SemanticSearchTimeoutSeconds,
            SemanticInvestmentAnalysisTimeoutSeconds = dto.SemanticInvestmentAnalysisTimeoutSeconds,
            SemanticTrackingTimeoutSeconds = dto.SemanticTrackingTimeoutSeconds,
            TopK = dto.TopK,
            TopP = dto.TopP,
            IsEnabled = dto.IsEnabled,
            AutoDownloadModels = dto.AutoDownloadModels,
            EnableCloudFallback = dto.EnableCloudFallback,
            EnableCostTracking = dto.EnableCostTracking,
            EnableLlmUrlRanking = dto.EnableLlmUrlRanking,
            MaxLlmUrlRankingCallsPerRun = dto.MaxLlmUrlRankingCallsPerRun,
            MaxLlmUrlRankingCallsPerDomain = dto.MaxLlmUrlRankingCallsPerDomain,
            LlmUrlRankingBatchSize = dto.LlmUrlRankingBatchSize,
            UrlPatternCacheMinConfidence = dto.UrlPatternCacheMinConfidence,
            UrlPatternCacheMinSupport = dto.UrlPatternCacheMinSupport,
            UrlPatternStalenessDays = dto.UrlPatternStalenessDays,
            EnableUrlEmbeddingFastPath = dto.EnableUrlEmbeddingFastPath,
            // Extraction behavior settings
            ExtractionMaxRetries = dto.ExtractionMaxRetries,
            ExtractionRetryDelaySeconds = dto.ExtractionRetryDelaySeconds,
            ExtractionCircuitBreakerFailureThreshold = dto.ExtractionCircuitBreakerFailureThreshold,
            ExtractionCircuitBreakerRecoverySeconds = dto.ExtractionCircuitBreakerRecoverySeconds,
            ExtractionCircuitBreakerSuccessThreshold = dto.ExtractionCircuitBreakerSuccessThreshold,
            ExtractionPatternCacheTtlSeconds = dto.ExtractionPatternCacheTtlSeconds,
            ExtractionPatternCacheMaxEntries = dto.ExtractionPatternCacheMaxEntries,
            ExtractionPatternMinSimilarity = dto.ExtractionPatternMinSimilarity,
            ExtractionBaseConfidence = dto.ExtractionBaseConfidence,
            SailboatDataQualityThreshold = dto.SailboatDataQualityThreshold
        };
        await _llmConfig.UpdateLlmConfigurationAsync(request, cancellationToken);
    }

    private async Task ImportServiceUrlConfigurationAsync(ServiceUrlConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateServiceUrlConfigurationRequest
        {
            QdrantUrl = dto.QdrantUrl,
            FlareSolverrUrl = dto.FlareSolverrUrl,
            BackendUrl = dto.BackendUrl,
            RedisUrl = dto.RedisUrl,
            QdrantUrlExternal = dto.QdrantUrlExternal,
            FlareSolverrUrlExternal = dto.FlareSolverrUrlExternal,
            RedisUrlExternal = dto.RedisUrlExternal,
            QdrantEnabled = dto.QdrantEnabled,
            RedisEnabled = dto.RedisEnabled,
            FlareSolverrEnabled = dto.FlareSolverrEnabled,
            ConnectionTimeoutSeconds = dto.ConnectionTimeoutSeconds,
            ReadTimeoutSeconds = dto.ReadTimeoutSeconds
        };
        await _serviceUrl.UpdateServiceUrlConfigurationAsync(request, cancellationToken);
    }

    private async Task ImportScraperServiceConfigurationAsync(ScraperServiceConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateScraperServiceConfigurationRequest
        {
            PythonServiceUrl = dto.PythonServiceUrl,
            PythonServicePort = dto.PythonServicePort,
            DelayBetweenRequests = dto.DelayBetweenRequests,
            RequestTimeout = dto.RequestTimeout,
            RetryAttempts = dto.RetryAttempts,
            MaxPagesPerScraper = dto.MaxPagesPerScraper,
            MaxDepth = dto.MaxDepth,
            MaxListingsToProcess = dto.MaxListingsToProcess,
            ScoreThreshold = dto.ScoreThreshold,
            RelevanceThreshold = dto.RelevanceThreshold,
            SimulateUser = dto.SimulateUser,
            Headless = dto.Headless,
            RespectRobotsTxt = dto.RespectRobotsTxt,
            EnableSessionPersistence = dto.EnableSessionPersistence,
            UserAgent = dto.UserAgent,
            EnableProxies = dto.EnableProxies,
            ProxyProvider = dto.ProxyProvider,
            ProxyEndpoint = dto.ProxyEndpoint,
            StreamCompressionThresholdBytes = dto.StreamCompressionThresholdBytes
        };
        await _scraperService.UpdateScraperServiceConfigurationAsync(request, cancellationToken);
    }

    private async Task ImportImageProcessingConfigurationAsync(ImageProcessingConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateImageProcessingConfigurationRequest
        {
            StorageType = dto.StorageType,
            LocalImagePath = dto.LocalImagePath,
            LocalImageUrl = dto.LocalImageUrl,
            ProcessedImagePath = dto.ProcessedImagePath,
            ProcessedImageUrl = dto.ProcessedImageUrl,
            CdnBaseUrl = dto.CdnBaseUrl,
            AzureContainerName = dto.AzureContainerName,
            AwsRegion = dto.AwsRegion,
            AwsBucketName = dto.AwsBucketName,
            GcsProjectId = dto.GcsProjectId,
            GcsBucketName = dto.GcsBucketName,
            MaxConcurrentUploads = dto.MaxConcurrentUploads,
            MaxImageSizeBytes = dto.MaxImageSizeBytes,
            MaxConcurrentProcessing = dto.MaxConcurrentProcessing,
            ImageQuality = dto.ImageQuality,
            OutputFormat = dto.OutputFormat,
            WatermarkText = dto.WatermarkText,
            EnableAutoProcessing = dto.EnableAutoProcessing,
            BackgroundProcessingInterval = dto.BackgroundProcessingInterval,
            BackgroundBatchSize = dto.BackgroundBatchSize,
            MaxConcurrentDownloads = dto.MaxConcurrentDownloads,
            ImageDownloadTimeout = dto.ImageDownloadTimeout,
            ImageDownloadRetryAttempts = dto.ImageDownloadRetryAttempts,
            EnableUrlValidation = dto.EnableUrlValidation,
            UrlValidationTimeout = dto.UrlValidationTimeout,
            MaxConcurrentValidation = dto.MaxConcurrentValidation,
            AllowDownloadOnValidationTimeout = dto.AllowDownloadOnValidationTimeout,
            VisionAnalysisModel = dto.VisionAnalysisModel,
            MaxConcurrentVisionAnalysis = dto.MaxConcurrentVisionAnalysis,
            VisionAnalysisTimeout = dto.VisionAnalysisTimeout,
            AutoSetPrimaryImage = dto.AutoSetPrimaryImage,
            AutoReorderImages = dto.AutoReorderImages,
            MinQualityScore = dto.MinQualityScore
        };
        await _imageProcessing.UpdateImageProcessingConfigurationAsync(request, cancellationToken);
    }

    private async Task ImportQualityThresholdsConfigurationAsync(QualityThresholdsConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateQualityThresholdsConfigurationRequest
        {
            SailboatQualityThreshold = dto.SailboatQualityThreshold,
            GeneralQualityThreshold = dto.GeneralQualityThreshold,
            BoatListingThreshold = dto.BoatListingThreshold,
            YachtListingThreshold = dto.YachtListingThreshold,
            MinConfidenceScore = dto.MinConfidenceScore,
            ConfidenceValidityThreshold = dto.ConfidenceValidityThreshold,
            SuccessRateThreshold = dto.SuccessRateThreshold,
            FieldSuccessRateThreshold = dto.FieldSuccessRateThreshold,
            MinimumYear = dto.MinimumYear,
            MaximumYear = dto.MaximumYear,
            ExtractionAutoApprovalThreshold = dto.ExtractionAutoApprovalThreshold,
            ExtractionReviewThreshold = dto.ExtractionReviewThreshold,
            ExtractionRejectionThreshold = dto.ExtractionRejectionThreshold,
            MinPrice = dto.MinPrice,
            MaxPrice = dto.MaxPrice,
            MinLength = dto.MinLength,
            MaxLength = dto.MaxLength,
            RequiredFields = dto.RequiredFields
        };
        await _reliability.UpdateQualityThresholdsConfigurationAsync(request, cancellationToken);
    }

    private async Task ImportResilienceConfigurationAsync(ResilienceConfigurationExportDto dto, CancellationToken cancellationToken = default)
    {
        var request = new UpdateResilienceConfigurationRequest
        {
            MaxRetries = dto.MaxRetries,
            BaseDelaySeconds = dto.BaseDelaySeconds,
            MaxDelaySeconds = dto.MaxDelaySeconds,
            TimeoutSeconds = dto.TimeoutSeconds,
            CircuitBreakerFailureThreshold = dto.CircuitBreakerFailureThreshold,
            CircuitBreakerDurationSeconds = dto.CircuitBreakerDurationSeconds,
            EnableCircuitBreaker = dto.EnableCircuitBreaker,
            BulkheadMaxParallelization = dto.BulkheadMaxParallelization,
            BulkheadMaxQueuingActions = dto.BulkheadMaxQueuingActions,
            PythonScraperMaxRetries = dto.PythonScraperMaxRetries,
            PythonScraperBaseDelay = dto.PythonScraperBaseDelay,
            PythonScraperMaxDelay = dto.PythonScraperMaxDelay,
            PythonScraperTimeout = dto.PythonScraperTimeout,
            PythonScraperCBDuration = dto.PythonScraperCBDuration
        };
        await _reliability.UpdateResilienceConfigurationAsync(request, cancellationToken);
    }

    /// <summary>
    /// W1-10: Strip embedded user:password from a URI string before export.
    /// Returns the input unchanged when it does not parse as an absolute URI
    /// (preserves "redis://" / "tcp://" / template strings) or carries no
    /// userinfo. Always export-only — import accepts full URLs.
    /// </summary>
    private static string? RedactUriUserinfo(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri)) return raw;
        if (string.IsNullOrEmpty(uri.UserInfo)) return raw;

        var builder = new UriBuilder(uri)
        {
            UserName = string.Empty,
            Password = string.Empty
        };
        return builder.Uri.ToString();
    }
}
