namespace SailNexus.DTOs.Boats;

public class MarketTrendAnalysisResult
{
    public string TrendType { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Impact { get; set; } // -100 to 100
    public string Timeframe { get; set; } = "";
    public decimal Confidence { get; set; }
}