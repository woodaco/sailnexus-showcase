using SailNexus.DTOs.Analytics;

namespace SailNexus.DTOs.Boats;

public class MarketTrendPrediction
{
    public List<PricePrediction> PricePredictions { get; set; } = new();
    public List<SeasonalPattern> SeasonalPatterns { get; set; } = new();
    public List<string> InfluencingFactors { get; set; } = new();
    public decimal ConfidenceLevel { get; set; } // 0-100
    public string Recommendation { get; set; } = "";
    public DateTime GeneratedAt { get; set; }
}