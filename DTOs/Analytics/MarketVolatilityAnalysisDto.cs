namespace SailNexus.DTOs.Analytics;

public class MarketVolatilityAnalysisDto
{
    public decimal VolatilityIndex { get; set; }
    public string RiskLevel { get; set; } = string.Empty;
    public decimal StandardDeviation { get; set; }
    public List<VolatilityPeriod> HighVolatilityPeriods { get; set; } = new();
    public decimal PredictedVolatility { get; set; }
}