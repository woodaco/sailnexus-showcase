namespace SailNexus.DTOs.Analytics;

public class TrendingBoatResult
{
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int ListingCount { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal PriceChangePercent { get; set; }
    public int DaysOnMarketTrend { get; set; }
}
