using SailNexus.DTOs.Semantic;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Semantic-intelligence scraper callbacks: analysis, market intelligence,
/// recommendations, learning feedback.
///
/// Narrow surface carved out of the old <c>IScraperCallbackManager</c>
/// god-interface (T-0688 Wave E). Invoked from
/// <see cref="SailNexus.Services.Scrapers.StreamMessageDispatcher"/> for
/// the scraper:semantic stream (semantic_analysis / market_intelligence /
/// recommendations / learning_feedback kinds).
///
/// Adaptive-learning rule data flows through the separate
/// scraper:learning_rules stream into <see cref="SailNexus.Services.AdaptiveLearning.IAdaptiveLearningEventConsumer"/>,
/// not this service.
/// </summary>
public interface IScraperSemanticCallbackService
{
    Task<SemanticAnalysisProcessingResult> ProcessSemanticAnalysisAsync(SemanticAnalysisCallbackRequest request);

    Task<MarketIntelligenceProcessingResult> ProcessMarketIntelligenceAsync(MarketIntelligenceCallbackRequest request);

    Task<RecommendationsProcessingResult> ProcessRecommendationsAsync(RecommendationsCallbackRequest request);

    Task<LearningFeedbackProcessingResult> ProcessLearningFeedbackAsync(LearningFeedbackCallbackRequest request);
}
