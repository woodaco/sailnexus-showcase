namespace SailNexus.DTOs.Analytics;

public class PriceDistributionResult
{
    public List<PriceBucket> Buckets { get; set; } = new();
    public decimal OverallAverage { get; set; }
    public decimal OverallMedian { get; set; }
    public int TotalListings { get; set; }
}
