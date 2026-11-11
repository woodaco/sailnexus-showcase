namespace SailNexus.DTOs.Analytics;

/// <summary>
/// One row of the `DailyMetrics` pre-aggregation, or one on-the-fly
/// bucket when the analytics request is scoped to a segment.
/// </summary>
public class DailyMetricsDto
{
    public DateTime Date { get; set; }
    public decimal AveragePrice { get; set; }
    public int TotalListings { get; set; }
    public int NewListings { get; set; }
    public int PriceChanges { get; set; }
    public decimal AverageLength { get; set; }
}
