namespace SailNexus.DTOs.Analytics;

public class SellerBehaviorAnalysisDto
{
    public string Platform { get; set; } = string.Empty;
    public decimal AveragePricingStrategy { get; set; } // % above/below market
    public int AverageListingDuration { get; set; }
    public Dictionary<string, decimal> PriceAdjustmentPatterns { get; set; } = new();
    public List<string> CommonListingMistakes { get; set; } = new();
}