using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Analytics;

public class MarketPredictionAnalysis
{
    public decimal CurrentMarketValue { get; set; }

    public decimal PredictedValue6Months { get; set; }

    public decimal PredictedValue1Year { get; set; }

    public decimal PredictedValue3Years { get; set; }

    public decimal PredictedValue5Years { get; set; }

    public decimal DepreciationRate { get; set; }

    public string MarketTrend { get; set; } = "";

    public SeasonalMarketFactors SeasonalFactors { get; set; } = new();

    public MarketDemandAnalysis DemandAnalysis { get; set; } = new();

    public MarketValueFactors FactorsInfluencingValue { get; set; } = new();

    public MarketLiquidityAnalysis LiquidityAnalysis { get; set; } = new();

    public MarketInvestmentRecommendation InvestmentRecommendation { get; set; } = new();

    public List<MarketComparableDto> MarketComparables { get; set; } = new();

    public EconomicMarketIndicators EconomicIndicators { get; set; } = new();

    [JsonPropertyName("confidence")]
    [Range(0, 100)]
    public int Confidence { get; set; }

    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// True when the result is a fallback/estimate because the LLM analysis failed.
    /// Callers and UI should treat these values as unreliable.
    /// </summary>
    public bool IsEstimated { get; set; }

}