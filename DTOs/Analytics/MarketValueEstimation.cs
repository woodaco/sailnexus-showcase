namespace SailNexus.DTOs.Analytics;

public class MarketValueEstimation
{
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public decimal Length { get; set; }
    public decimal EstimatedValue { get; set; }
    public decimal ValueRangeLow { get; set; }
    public decimal ValueRangeHigh { get; set; }
    public decimal ConfidenceScore { get; set; }
    public int ComparableCount { get; set; }
    public List<string> FactorsConsidered { get; set; } = new();
}
