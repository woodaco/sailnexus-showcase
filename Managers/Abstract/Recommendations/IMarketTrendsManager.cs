// Narrow interface extracted from the old IRecommendationManager god-interface
// as part of T-0688. Owns market-trend prediction (LLM-narrated) and the
// seasonal-insight feed (regional seasonality, buying-window copy).

using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;

namespace SailNexus.Managers.Abstract.Recommendations;

public interface IMarketTrendsManager
{
    Task<MarketTrendPrediction> PredictMarketTrendsAsync(RecommendationRequest request);

    Task<SeasonalInsight> GetSeasonalInsightsAsync(RecommendationRequest request);
}
