namespace SailNexus.DTOs.Analytics;

public class TrendAnalysisDto
{
    public TrendDirection QualityTrend { get; set; }
    public double TrendStrength { get; set; } // 0-1
    public List<string> ImprovingAreas { get; set; } = new();
    public List<string> DegradingAreas { get; set; } = new();
    public List<string> Insights { get; set; } = new();
}