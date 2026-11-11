namespace SailNexus.DTOs.Analytics;

public class MarketGapDto
{
    public decimal BudgetRange { get; set; }
    public string GapDescription { get; set; } = string.Empty;
    public int UnmetDemand { get; set; }
    public List<string> MissingFeatures { get; set; } = new();
    public decimal OpportunityScore { get; set; }
}