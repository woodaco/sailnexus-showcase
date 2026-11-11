namespace SailNexus.DTOs.Analytics;

public class SeasonalVolatilityDto
{
    public Dictionary<string, decimal> MonthlyVolatility { get; set; } = new();
    public string MostVolatileSeason { get; set; } = string.Empty;
    public string LeastVolatileSeason { get; set; } = string.Empty;
    public decimal AnnualVolatilityRange { get; set; }
    public List<string> PredictablePatterns { get; set; } = new();
}