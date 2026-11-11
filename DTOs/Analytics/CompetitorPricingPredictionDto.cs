namespace SailNexus.DTOs.Analytics;

public class CompetitorPricingPredictionDto
{
    public string Platform { get; set; } = string.Empty;
    public string Competitor { get; set; } = string.Empty;
    public decimal PredictedPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public string PricingStrategy { get; set; } = string.Empty;
    public DateTime PredictionDate { get; set; }
}