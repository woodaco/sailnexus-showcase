
namespace SailNexus.DTOs.Analytics;

public class DemandTrend
{
    public string TrendType { get; set; } = "";

    public string Direction { get; set; } = "";

    public string Strength { get; set; } = "";

    public string Timeframe { get; set; } = "";

    public decimal ImpactOnPrice { get; set; }
}