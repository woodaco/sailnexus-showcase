using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticCallbacksManager : ISemanticCallbacksManager
{
    private readonly IAnalysisResultService _analysisResults;
    private readonly IMarketIntelligenceResultService _marketIntelligence;
    private readonly IRecommendationResultService _recommendationResults;
    private readonly IAdaptiveLearningResultService _learningResults;
    private readonly ISemanticResultPersistence _persistence;
    private readonly ILogger<SemanticCallbacksManager> _logger;

    public event EventHandler<SemanticAnalysisCompletedEventArgs>? AnalysisCompleted;
    public event EventHandler<SemanticAnalysisFailedEventArgs>? AnalysisFailed;
    public event EventHandler<SemanticLearningEventArgs>? LearningEventOccurred;

    public SemanticCallbacksManager(
        IAnalysisResultService analysisResults,
        IMarketIntelligenceResultService marketIntelligence,
        IRecommendationResultService recommendationResults,
        IAdaptiveLearningResultService learningResults,
        ISemanticResultPersistence persistence,
        ILogger<SemanticCallbacksManager> logger)
    {
        _analysisResults = analysisResults;
        _marketIntelligence = marketIntelligence;
        _recommendationResults = recommendationResults;
        _learningResults = learningResults;
        _persistence = persistence;
        _logger = logger;
    }

    public async Task<bool> ProcessSemanticAnalysisCallbackAsync(SemanticAnalysisCallbackRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Processing semantic analysis callback for run {RunId}, scraper {ScraperId}",
                request.RunId, request.ScraperId);

            var analysisType = SemanticPayloadHelpers.ParseAnalysisTypeFromId(request.AnalysisResults?.AnalysisId);

            var analysisResult = new SemanticAnalysisResult
            {
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                AnalysisId = request.AnalysisResults?.AnalysisId ?? $"unknown_{request.RunId}",
                AnalysisType = analysisType,
                ConfidenceScore = request.AnalysisResults?.ConfidenceScore ?? 0,
                ProcessingTimeMs = request.AnalysisResults?.ProcessingTimeMs ?? 0,
                ComponentsUsed = string.Join(",", request.AnalysisResults?.ComponentsUsed ?? new List<string>()),
                InsightsSummary = request.AnalysisResults?.InsightsSummary ?? string.Empty,
                Success = true,
                CreatedAt = DateTime.UtcNow
            };

            var resultDto = await _analysisResults.CreateAnalysisResultAsync(analysisResult);

            if (request.AnalysisResults != null)
            {
                await _persistence.ProcessSpecificAnalysisResultsAsync(analysisResult, request.AnalysisResults);
            }

            AnalysisCompleted?.Invoke(this, new SemanticAnalysisCompletedEventArgs
            {
                AnalysisResultId = resultDto.Id,
                AnalysisType = analysisType.ToString(),
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                ConfidenceScore = analysisResult.ConfidenceScore,
                ProcessingTimeMs = analysisResult.ProcessingTimeMs,
                CompletedAt = analysisResult.CreatedAt
            });

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing semantic analysis callback");

            AnalysisFailed?.Invoke(this, new SemanticAnalysisFailedEventArgs
            {
                AnalysisId = request.AnalysisResults?.AnalysisId ?? "unknown",
                AnalysisType = "unknown",
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                ErrorMessage = ex.Message,
                FailedAt = DateTime.UtcNow
            });

            return false;
        }
    }

    public async Task<bool> ProcessMarketIntelligenceCallbackAsync(MarketIntelligenceCallbackRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Processing market intelligence callback for run {RunId}, scraper {ScraperId}",
                request.RunId, request.ScraperId);

            var intelligenceResult = new MarketIntelligenceResult
            {
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                AnalysisId = request.IntelligenceResults?.AnalysisId ?? $"market_{request.RunId}",
                AnalysisScope = "comprehensive",
                MarketOverview = request.IntelligenceResults?.MarketIntelligence?.MarketOverview?.ToString(),
                ConfidenceScore = request.IntelligenceResults?.ConfidenceScore ?? 0.8m,
                ProcessingTimeMs = request.IntelligenceResults?.ProcessingTimeMs ?? 0,
                DataPointsAnalyzed = request.IntelligenceResults?.TotalItemsAnalyzed ?? 0,
                Success = true,
                CreatedAt = DateTime.UtcNow
            };

            await _marketIntelligence.CreateMarketIntelligenceResultAsync(intelligenceResult);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing market intelligence callback");
            return false;
        }
    }

    public async Task<bool> ProcessRecommendationsCallbackAsync(RecommendationsCallbackRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Processing recommendations callback for run {RunId}, scraper {ScraperId}",
                request.RunId, request.ScraperId);

            var recommendationResult = new SemanticRecommendationResult
            {
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                AnalysisId = request.Recommendations?.AnalysisId ?? $"rec_{request.RunId}",
                RecommendationType = Enum.TryParse<RecommendationType>(request.Recommendations?.Recommendations?.RecommendationType, out var recType) ? recType : RecommendationType.Personalized,
                RecommendationContext = "buyer",
                ConfidenceScore = request.Recommendations?.ConfidenceScore ?? 0.8m,
                TotalRecommendations = request.Recommendations?.Recommendations?.TotalRecommendations ?? 0,
                ProcessingTimeMs = request.Recommendations?.ProcessingTimeMs ?? 0,
                Success = true,
                CreatedAt = DateTime.UtcNow
            };

            var recommendationData = request.Recommendations?.Recommendations;
            if (recommendationData != null)
            {
                recommendationResult.Explanation = recommendationData.Explanation;
            }

            var resultDto = await _recommendationResults.CreateRecommendationResultAsync(recommendationResult);

            if (request.Recommendations?.Recommendations != null)
            {
                await _persistence.ProcessRecommendationItemsAsync(resultDto.Id, request.Recommendations.Recommendations);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing recommendations callback");
            return false;
        }
    }

    public async Task<bool> ProcessLearningFeedbackCallbackAsync(LearningFeedbackCallbackRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Processing learning feedback callback for run {RunId}, scraper {ScraperId}",
                request.RunId, request.ScraperId);

            var learningResult = new AdaptiveLearningResult
            {
                ScraperRunId = request.RunId,
                ScraperId = request.ScraperId,
                AnalysisId = request.Adaptations.LearningEventId ?? $"learning_{request.RunId}",
                LearningEventId = request.Adaptations.LearningEventId,
                LearningValue = request.Adaptations.Adaptations.LearningValue,
                NewRulesCreated = request.Adaptations.Adaptations.NewRulesCreated,
                AdaptationsApplied = request.Adaptations.Adaptations.AdaptationsApplied,
                PerformanceImprovement = request.Adaptations.Adaptations.PerformanceImprovement,
                PatternsDiscovered = request.Adaptations.Adaptations.PatternsDiscovered,
                ModelUpdates = request.Adaptations.Adaptations.ModelUpdates,
                ProcessingTimeMs = request.Adaptations.ProcessingTimeMs,
                Success = request.Adaptations.Success,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var adaptationsData = request.Adaptations.Adaptations;
            learningResult.LearningMode = adaptationsData.LearningMode;

            var resultDto = await _learningResults.CreateLearningResultAsync(learningResult);

            await _persistence.ProcessLearningRulesAsync(resultDto.Id, request.Adaptations.Adaptations);

            LearningEventOccurred?.Invoke(this, new SemanticLearningEventArgs
            {
                LearningResultId = resultDto.Id,
                LearningEventId = learningResult.LearningEventId ?? "",
                LearningValue = learningResult.LearningValue,
                NewRulesCreated = learningResult.NewRulesCreated,
                AdaptationsApplied = learningResult.AdaptationsApplied,
                PerformanceImprovement = learningResult.PerformanceImprovement,
                OccurredAt = learningResult.CreatedAt
            });

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing learning feedback callback");
            return false;
        }
    }
}
