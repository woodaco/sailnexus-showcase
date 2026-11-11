namespace SailNexus.DTOs.Analytics;

public class SeasonalPattern
{
    public int Month { get; set; }
    public string MonthName { get; set; } = "";
    public decimal AveragePrice { get; set; }
    public int ListingCount { get; set; }
    public int SalesCount { get; set; }
    public decimal AverageDaysOnMarket { get; set; }
    public decimal SeasonalityIndex { get; set; }
}
