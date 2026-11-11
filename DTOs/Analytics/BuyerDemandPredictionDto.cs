namespace SailNexus.DTOs.Analytics;

public class BuyerDemandPredictionDto
{
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string DemandLevel { get; set; } = string.Empty;
    public decimal DemandScore { get; set; }
    public int EstimatedBuyers { get; set; }
    public List<string> PeakDemandPeriods { get; set; } = new();
}