namespace SailNexus.DTOs.Analytics;

// DTOs for IAnalyticsEngine return types
public class PriceMovementPredictionDto
{
    public decimal PredictedPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal PercentageChange { get; set; }
    public string Direction { get; set; } = string.Empty; // "up", "down", "stable"
    public decimal Confidence { get; set; }
    public List<string> Factors { get; set; } = new();
    public Dictionary<string, decimal> InfluencingMetrics { get; set; } = new();
}