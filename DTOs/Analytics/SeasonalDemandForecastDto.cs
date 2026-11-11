namespace SailNexus.DTOs.Analytics;

public class SeasonalDemandForecastDto
{
    public string Region { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public decimal DemandMultiplier { get; set; }
    public List<string> HighDemandBoatTypes { get; set; } = new();
    public string OptimalListingTime { get; set; } = string.Empty;
}