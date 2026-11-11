namespace SailNexus.DTOs.Analytics;

public class BuyerBehaviorAnalysisDto
{
    public string Region { get; set; } = string.Empty;
    public Dictionary<string, decimal> PreferredPriceRanges { get; set; } = new();
    public List<string> PopularFeatures { get; set; } = new();
    public Dictionary<string, int> SearchPatterns { get; set; } = new();
    public string PeakActivityTime { get; set; } = string.Empty;
    public decimal AverageBudget { get; set; }
}