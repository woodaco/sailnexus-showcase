// ILlmConfigurationManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1 —
// LLM family). Body identical to the original
// ConfigurationManager.Llm.cs partial; only the DI surface is narrowed.

using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmConfigurationManager : ILlmConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<LlmConfigurationManager> _logger;

    public LlmConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<LlmConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<LlmConfiguration> GetLlmConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            _logger.LogInformation("No LLM configuration found in database — creating and persisting default configuration");
            config = CreateDefaultLlmConfiguration();
            _context.LlmConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Default LLM configuration persisted (Id={ConfigId}, Model={Model})",
                config.Id, config.ModelName);
        }
        else
        {
            _logger.LogDebug("Loaded LLM configuration from database (Id={ConfigId}, Model={Model})",
                config.Id, config.ModelName);
        }

        return config;
    }

    public async Task<LlmConfiguration?> GetLlmConfigurationSafeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM config DB query failed - returning null for Python startup");
            return null;
        }
    }

    public async Task<LlmConfiguration> UpdateLlmConfigurationAsync(UpdateLlmConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new LlmConfiguration { CreatedAt = DateTime.UtcNow };
            _context.LlmConfigurations.Add(config);
        }

        // Validate the proposed update before applying. Throws ConfigurationValidationException
        // on any invariant violation (token budget math, timeout/temperature/topP ranges, etc).
        // The controller catches the exception and returns 400 with the full equation.
        LlmConfigurationValidator.Validate(request, config);

        // Update only provided fields (model names are derived from routing chains, not set here)
        if (request.VisionEnabled.HasValue) config.VisionEnabled = request.VisionEnabled.Value;
        if (request.EmbeddingEnabled.HasValue) config.EmbeddingEnabled = request.EmbeddingEnabled.Value;
        if (request.EmbeddingDimension.HasValue) config.EmbeddingDimension = request.EmbeddingDimension.Value;
        if (request.EmbeddingTimeoutSeconds.HasValue) config.EmbeddingTimeoutSeconds = request.EmbeddingTimeoutSeconds.Value;
        if (request.MaxTokens.HasValue) config.MaxTokens = request.MaxTokens.Value;
        if (request.Temperature.HasValue) config.Temperature = request.Temperature.Value;
        if (request.ContextWindowSize.HasValue) config.ContextWindowSize = request.ContextWindowSize.Value;
        if (request.NumPredict.HasValue) config.NumPredict = request.NumPredict.Value;

        // All timeout settings
        if (request.TimeoutSeconds.HasValue) config.TimeoutSeconds = request.TimeoutSeconds.Value;
        if (request.ConditionAnalysisTimeoutSeconds.HasValue) config.ConditionAnalysisTimeoutSeconds = request.ConditionAnalysisTimeoutSeconds.Value;
        if (request.MarketPredictionTimeoutSeconds.HasValue) config.MarketPredictionTimeoutSeconds = request.MarketPredictionTimeoutSeconds.Value;
        if (request.MarketContextTimeoutSeconds.HasValue) config.MarketContextTimeoutSeconds = request.MarketContextTimeoutSeconds.Value;
        if (request.NegotiationStrategyTimeoutSeconds.HasValue) config.NegotiationStrategyTimeoutSeconds = request.NegotiationStrategyTimeoutSeconds.Value;
        if (request.AuthenticityCheckTimeoutSeconds.HasValue) config.AuthenticityCheckTimeoutSeconds = request.AuthenticityCheckTimeoutSeconds.Value;
        if (request.NaturalLanguageSearchTimeoutSeconds.HasValue) config.NaturalLanguageSearchTimeoutSeconds = request.NaturalLanguageSearchTimeoutSeconds.Value;
        if (request.DataExtractionTimeoutSeconds.HasValue) config.DataExtractionTimeoutSeconds = request.DataExtractionTimeoutSeconds.Value;
        if (request.BoatResearchTimeoutSeconds.HasValue) config.BoatResearchTimeoutSeconds = request.BoatResearchTimeoutSeconds.Value;
        if (request.TextGenerationTimeoutSeconds.HasValue) config.TextGenerationTimeoutSeconds = request.TextGenerationTimeoutSeconds.Value;
        if (request.SemanticRecommendationsTimeoutSeconds.HasValue) config.SemanticRecommendationsTimeoutSeconds = request.SemanticRecommendationsTimeoutSeconds.Value;
        if (request.SemanticSearchTimeoutSeconds.HasValue) config.SemanticSearchTimeoutSeconds = request.SemanticSearchTimeoutSeconds.Value;
        if (request.SemanticInvestmentAnalysisTimeoutSeconds.HasValue) config.SemanticInvestmentAnalysisTimeoutSeconds = request.SemanticInvestmentAnalysisTimeoutSeconds.Value;
        if (request.SemanticTrackingTimeoutSeconds.HasValue) config.SemanticTrackingTimeoutSeconds = request.SemanticTrackingTimeoutSeconds.Value;

        if (request.TopK.HasValue) config.TopK = request.TopK.Value;
        if (request.TopP.HasValue) config.TopP = request.TopP.Value;
        if (request.IsEnabled.HasValue) config.IsEnabled = request.IsEnabled.Value;
        if (request.AutoDownloadModels.HasValue) config.AutoDownloadModels = request.AutoDownloadModels.Value;
        if (request.MaxContentTokens.HasValue) config.MaxContentTokens = request.MaxContentTokens.Value;
        if (request.SailboatDataExtractionTimeoutSeconds.HasValue) config.SailboatDataExtractionTimeoutSeconds = request.SailboatDataExtractionTimeoutSeconds.Value;
        if (request.EnrichmentTotalTimeoutSeconds.HasValue) config.EnrichmentTotalTimeoutSeconds = request.EnrichmentTotalTimeoutSeconds.Value;
        if (request.DefaultProviderId.HasValue) config.DefaultProviderId = request.DefaultProviderId.Value;
        // Per-operation-type provider routing: 0 = clear to null (unassign), positive = set provider
        if (request.TextProviderId.HasValue)
            config.TextProviderId = request.TextProviderId.Value == 0 ? null : request.TextProviderId.Value;
        if (request.EmbeddingProviderId.HasValue)
            config.EmbeddingProviderId = request.EmbeddingProviderId.Value == 0 ? null : request.EmbeddingProviderId.Value;
        if (request.VisionProviderId.HasValue)
            config.VisionProviderId = request.VisionProviderId.Value == 0 ? null : request.VisionProviderId.Value;
        if (request.EnableCloudFallback.HasValue) config.EnableCloudFallback = request.EnableCloudFallback.Value;
        if (request.EnableCostTracking.HasValue) config.EnableCostTracking = request.EnableCostTracking.Value;
        if (!string.IsNullOrEmpty(request.ServerSelectionStrategy)
            && Enum.TryParse<LlmServerSelectionStrategy>(request.ServerSelectionStrategy, true, out var strategy))
        {
            config.ServerSelectionStrategy = strategy;
        }
        if (request.EnableLlmUrlRanking.HasValue) config.EnableLlmUrlRanking = request.EnableLlmUrlRanking.Value;
        if (request.MaxLlmUrlRankingCallsPerRun.HasValue) config.MaxLlmUrlRankingCallsPerRun = request.MaxLlmUrlRankingCallsPerRun.Value;
        if (request.MaxLlmUrlRankingCallsPerDomain.HasValue) config.MaxLlmUrlRankingCallsPerDomain = request.MaxLlmUrlRankingCallsPerDomain.Value;
        if (request.LlmUrlRankingBatchSize.HasValue) config.LlmUrlRankingBatchSize = request.LlmUrlRankingBatchSize.Value;
        if (request.UrlPatternCacheMinConfidence.HasValue) config.UrlPatternCacheMinConfidence = request.UrlPatternCacheMinConfidence.Value;
        if (request.UrlPatternCacheMinSupport.HasValue) config.UrlPatternCacheMinSupport = request.UrlPatternCacheMinSupport.Value;
        if (request.UrlPatternStalenessDays.HasValue) config.UrlPatternStalenessDays = request.UrlPatternStalenessDays.Value;
        if (request.EnableUrlEmbeddingFastPath.HasValue) config.EnableUrlEmbeddingFastPath = request.EnableUrlEmbeddingFastPath.Value;

        // Extraction behavior settings
        if (request.ExtractionMaxRetries.HasValue) config.ExtractionMaxRetries = request.ExtractionMaxRetries.Value;
        if (request.ExtractionRetryDelaySeconds.HasValue) config.ExtractionRetryDelaySeconds = request.ExtractionRetryDelaySeconds.Value;
        if (request.ExtractionCircuitBreakerFailureThreshold.HasValue) config.ExtractionCircuitBreakerFailureThreshold = request.ExtractionCircuitBreakerFailureThreshold.Value;
        if (request.ExtractionCircuitBreakerRecoverySeconds.HasValue) config.ExtractionCircuitBreakerRecoverySeconds = request.ExtractionCircuitBreakerRecoverySeconds.Value;
        if (request.ExtractionCircuitBreakerSuccessThreshold.HasValue) config.ExtractionCircuitBreakerSuccessThreshold = request.ExtractionCircuitBreakerSuccessThreshold.Value;
        if (request.ExtractionPatternCacheTtlSeconds.HasValue) config.ExtractionPatternCacheTtlSeconds = request.ExtractionPatternCacheTtlSeconds.Value;
        if (request.ExtractionPatternCacheMaxEntries.HasValue) config.ExtractionPatternCacheMaxEntries = request.ExtractionPatternCacheMaxEntries.Value;
        if (request.ExtractionPatternMinSimilarity.HasValue) config.ExtractionPatternMinSimilarity = request.ExtractionPatternMinSimilarity.Value;
        if (request.ExtractionBaseConfidence.HasValue) config.ExtractionBaseConfidence = request.ExtractionBaseConfidence.Value;
        if (request.SailboatDataQualityThreshold.HasValue) config.SailboatDataQualityThreshold = request.SailboatDataQualityThreshold.Value;
        if (request.SimilarityFallbackMultiplier.HasValue) config.SimilarityFallbackMultiplier = request.SimilarityFallbackMultiplier.Value;

        config.UpdatedAt = DateTime.UtcNow;

        // Handle entity state
        var entry = _context.Entry(config);
        if (entry.State == EntityState.Detached)
        {
            _context.LlmConfigurations.Update(config);
        }
        else
        {
            entry.State = EntityState.Modified;
        }

        var savedCount = await _context.SaveChangesAsync(cancellationToken);

        // Fallback to direct SQL if needed (skip for in-memory DB in tests)
        if (savedCount == 0 && !_context.Database.IsInMemory())
        {
            _logger.LogWarning("UpdateLlmConfiguration: SaveChangesAsync returned 0 - using direct SQL update as fallback.");
            // Note: This fallback is a safety measure. EF Core should handle all fields automatically.
            // If this triggers frequently, investigate why change tracking isn't working.
            await _context.Database.ExecuteSqlRawAsync(
                @"UPDATE LlmConfigurations SET
                    ModelName = {0}, VisionModelName = {1}, VisionEnabled = {2},
                    EmbeddingModelName = {3}, EmbeddingEnabled = {4}, EmbeddingDimension = {5}, EmbeddingTimeoutSeconds = {6},
                    MaxTokens = {7}, Temperature = {8}, ContextWindowSize = {9}, NumPredict = {10},
                    TimeoutSeconds = {11}, ConditionAnalysisTimeoutSeconds = {12}, MarketPredictionTimeoutSeconds = {13},
                    NegotiationStrategyTimeoutSeconds = {14}, AuthenticityCheckTimeoutSeconds = {15},
                    NaturalLanguageSearchTimeoutSeconds = {16}, DataExtractionTimeoutSeconds = {17},
                    BoatResearchTimeoutSeconds = {18}, TextGenerationTimeoutSeconds = {19},
                    SemanticRecommendationsTimeoutSeconds = {20}, SemanticSearchTimeoutSeconds = {21},
                    SemanticInvestmentAnalysisTimeoutSeconds = {22}, SemanticTrackingTimeoutSeconds = {23},
                    TopK = {24}, TopP = {25}, IsEnabled = {26}, AutoDownloadModels = {27},
                    MaxContentTokens = {28}, SailboatDataExtractionTimeoutSeconds = {29},
                    EnrichmentTotalTimeoutSeconds = {30}, DefaultProviderId = {31},
                    EnableCloudFallback = {32}, EnableCostTracking = {33},
                    ServerSelectionStrategy = {34},
                    EnableLlmUrlRanking = {35}, MaxLlmUrlRankingCallsPerRun = {36},
                    MaxLlmUrlRankingCallsPerDomain = {37}, LlmUrlRankingBatchSize = {38},
                    UrlPatternCacheMinConfidence = {39}, UrlPatternCacheMinSupport = {40},
                    UrlPatternStalenessDays = {41}, EnableUrlEmbeddingFastPath = {42},
                    ExtractionMaxRetries = {43}, ExtractionRetryDelaySeconds = {44},
                    ExtractionCircuitBreakerFailureThreshold = {45}, ExtractionCircuitBreakerRecoverySeconds = {46},
                    ExtractionCircuitBreakerSuccessThreshold = {47}, ExtractionPatternCacheTtlSeconds = {48},
                    ExtractionPatternCacheMaxEntries = {49}, ExtractionPatternMinSimilarity = {50},
                    ExtractionBaseConfidence = {51}, SailboatDataQualityThreshold = {52},
                    MarketContextTimeoutSeconds = {53},
                    UpdatedAt = GETUTCDATE()
                WHERE Id = {54}",
                new object[] {
                config.ModelName, config.VisionModelName, config.VisionEnabled,
                config.EmbeddingModelName, config.EmbeddingEnabled, config.EmbeddingDimension, config.EmbeddingTimeoutSeconds,
                config.MaxTokens, config.Temperature, config.ContextWindowSize, config.NumPredict,
                config.TimeoutSeconds, config.ConditionAnalysisTimeoutSeconds, config.MarketPredictionTimeoutSeconds,
                config.NegotiationStrategyTimeoutSeconds, config.AuthenticityCheckTimeoutSeconds,
                config.NaturalLanguageSearchTimeoutSeconds, config.DataExtractionTimeoutSeconds,
                config.BoatResearchTimeoutSeconds, config.TextGenerationTimeoutSeconds,
                config.SemanticRecommendationsTimeoutSeconds, config.SemanticSearchTimeoutSeconds,
                config.SemanticInvestmentAnalysisTimeoutSeconds, config.SemanticTrackingTimeoutSeconds,
                config.TopK, config.TopP, config.IsEnabled, config.AutoDownloadModels,
                (object?)config.MaxContentTokens ?? DBNull.Value, config.SailboatDataExtractionTimeoutSeconds,
                config.EnrichmentTotalTimeoutSeconds, (object?)config.DefaultProviderId ?? DBNull.Value,
                config.EnableCloudFallback, config.EnableCostTracking,
                config.ServerSelectionStrategy.ToString(),
                config.EnableLlmUrlRanking, config.MaxLlmUrlRankingCallsPerRun,
                config.MaxLlmUrlRankingCallsPerDomain, config.LlmUrlRankingBatchSize,
                config.UrlPatternCacheMinConfidence, config.UrlPatternCacheMinSupport,
                config.UrlPatternStalenessDays, config.EnableUrlEmbeddingFastPath,
                config.ExtractionMaxRetries, config.ExtractionRetryDelaySeconds,
                config.ExtractionCircuitBreakerFailureThreshold, config.ExtractionCircuitBreakerRecoverySeconds,
                config.ExtractionCircuitBreakerSuccessThreshold, config.ExtractionPatternCacheTtlSeconds,
                config.ExtractionPatternCacheMaxEntries, config.ExtractionPatternMinSimilarity,
                config.ExtractionBaseConfidence, config.SailboatDataQualityThreshold,
                config.MarketContextTimeoutSeconds,
                config.Id }, cancellationToken);
        }

        _configProvider.InvalidateCache();
        _logger.LogInformation("LLM configuration updated: Model={Model}", config.ModelName);

        // Notify Python service of LLM config change with retry
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<LlmConfiguration> ResetLlmConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.LlmConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config != null)
        {
            _context.LlmConfigurations.Remove(config);
        }

        config = CreateDefaultLlmConfiguration();

        // Guardrail: if LlmDefaults.CreateDefault() ever produces an invalid config
        // (e.g. someone edits LlmDefaults.cs and accidentally re-introduces the 32768/32768
        // token budget overflow) this throws loudly at reset time instead of corrupting DB.
        LlmConfigurationValidator.ValidateEntity(config);

        _context.LlmConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _configProvider.InvalidateCache();
        _logger.LogInformation("LLM configuration reset to defaults");

        // Notify Python service of LLM config change with retry
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static LlmConfiguration CreateDefaultLlmConfiguration() => LlmDefaults.CreateDefault();
}
