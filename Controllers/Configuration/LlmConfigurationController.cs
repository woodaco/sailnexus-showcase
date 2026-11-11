using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmConfigurationController : ApiControllerBase
{
    private readonly ILlmConfigurationManager _llmConfig;
    private readonly ILogger<LlmConfigurationController> _logger;

    public LlmConfigurationController(
        ILlmConfigurationManager llmConfig,
        ILogger<LlmConfigurationController> logger)
    {
        _llmConfig = llmConfig;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<LlmConfigurationDto>>> GetLlmConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmConfig.GetLlmConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<LlmConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting LLM configuration");
            return StatusCode(500, ApiResponse<LlmConfigurationDto>.InternalError("Failed to get LLM configuration"));
        }
    }

    /// <summary>
    /// Update the LLM configuration settings.
    /// Returns 400 Bad Request with the full token budget equation in the body
    /// if the proposed update violates any LlmConfigurationValidator invariant.
    /// </summary>
    [HttpPut]
    public async Task<ActionResult<ApiResponse<LlmConfigurationDto>>> UpdateLlmConfiguration([FromBody] UpdateLlmConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmConfig.UpdateLlmConfigurationAsync(request, cancellationToken);
            _logger.LogInformation("LLM configuration updated: Model={Model}", config.ModelName);
            return Ok(ApiResponse<LlmConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (ConfigurationValidationException ex)
        {
            _logger.LogWarning("LLM configuration update rejected by validator: {Message}", ex.Message);
            return BadRequest(ApiResponse<LlmConfigurationDto>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating LLM configuration");
            return StatusCode(500, ApiResponse<LlmConfigurationDto>.InternalError("Failed to update LLM configuration"));
        }
    }

    /// <summary>
    /// Reset LLM configuration to defaults.
    /// Returns 500 if the built-in defaults in <see cref="LlmDefaults"/> are broken
    /// (e.g. NumPredict + PromptOverhead exceeds ContextWindowSize) — this should never
    /// happen in a shipped build; the LlmDefaultsTests guardrail catches it at CI time.
    /// </summary>
    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<LlmConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _llmConfig.ResetLlmConfigurationAsync(cancellationToken);
            _logger.LogInformation("LLM configuration reset to defaults");
            return Ok(ApiResponse<LlmConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (ConfigurationValidationException ex)
        {
            _logger.LogError(ex, "LlmDefaults produced an invalid configuration — this is a coding error");
            return StatusCode(500, ApiResponse<LlmConfigurationDto>.InternalError("LlmDefaults are internally inconsistent: " + ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting LLM configuration");
            return StatusCode(500, ApiResponse<LlmConfigurationDto>.InternalError("Failed to reset LLM configuration"));
        }
    }

    private static LlmConfigurationDto MapToDto(LlmConfiguration config)
    {
        return new LlmConfigurationDto
        {
            Id = config.Id,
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
            // Timeout settings — all operation-specific timeouts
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
            // Provider settings
            DefaultProviderId = config.DefaultProviderId,
            TextProviderId = config.TextProviderId,
            EmbeddingProviderId = config.EmbeddingProviderId,
            VisionProviderId = config.VisionProviderId,
            EnableCloudFallback = config.EnableCloudFallback,
            EnableCostTracking = config.EnableCostTracking,
            ServerSelectionStrategy = config.ServerSelectionStrategy.ToString(),
            // LLM-guided URL ranking
            EnableLlmUrlRanking = config.EnableLlmUrlRanking,
            MaxLlmUrlRankingCallsPerRun = config.MaxLlmUrlRankingCallsPerRun,
            MaxLlmUrlRankingCallsPerDomain = config.MaxLlmUrlRankingCallsPerDomain,
            LlmUrlRankingBatchSize = config.LlmUrlRankingBatchSize,
            // URL pattern learning cache thresholds
            UrlPatternCacheMinConfidence = config.UrlPatternCacheMinConfidence,
            UrlPatternCacheMinSupport = config.UrlPatternCacheMinSupport,
            UrlPatternStalenessDays = config.UrlPatternStalenessDays,
            EnableUrlEmbeddingFastPath = config.EnableUrlEmbeddingFastPath,
            // Extraction behavior settings
            ExtractionMaxRetries = config.ExtractionMaxRetries,
            ExtractionRetryDelaySeconds = config.ExtractionRetryDelaySeconds,
            ExtractionCircuitBreakerFailureThreshold = config.ExtractionCircuitBreakerFailureThreshold,
            ExtractionCircuitBreakerRecoverySeconds = config.ExtractionCircuitBreakerRecoverySeconds,
            ExtractionCircuitBreakerSuccessThreshold = config.ExtractionCircuitBreakerSuccessThreshold,
            ExtractionPatternCacheTtlSeconds = config.ExtractionPatternCacheTtlSeconds,
            ExtractionPatternCacheMaxEntries = config.ExtractionPatternCacheMaxEntries,
            ExtractionPatternMinSimilarity = config.ExtractionPatternMinSimilarity,
            ExtractionBaseConfidence = config.ExtractionBaseConfidence,
            SailboatDataQualityThreshold = config.SailboatDataQualityThreshold,
            SimilarityFallbackMultiplier = config.SimilarityFallbackMultiplier,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
