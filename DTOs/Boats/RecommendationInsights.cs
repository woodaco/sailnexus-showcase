using SailNexus.Models.Analytics;

namespace SailNexus.DTOs.Boats;

public class RecommendationInsights
{
    public string Summary { get; set; } = "";
    public List<string> KeyFindings { get; set; } = new();
    public List<MarketTrend> RelevantTrends { get; set; } = new();
}
