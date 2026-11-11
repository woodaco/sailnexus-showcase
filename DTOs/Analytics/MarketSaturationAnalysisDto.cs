namespace SailNexus.DTOs.Analytics;

public class MarketSaturationAnalysisDto
{
    public string Region { get; set; } = string.Empty;
    public string BoatType { get; set; } = string.Empty;
    public decimal SaturationLevel { get; set; }
    public int CurrentSupply { get; set; }
    public int EstimatedDemand { get; set; }
    public string MarketPhase { get; set; } = string.Empty;
    public List<string> GrowthOpportunities { get; set; } = new();
}