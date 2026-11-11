namespace SailNexus.DTOs.Analytics;

public class DaysOnMarketAnalysis
{
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public decimal AverageDaysOnMarket { get; set; }
    public decimal MedianDaysOnMarket { get; set; }
    public decimal FastestSale { get; set; }
    public decimal SlowestSale { get; set; }
    public int SampleSize { get; set; }
    public List<DaysOnMarketByPriceRange> ByPriceRange { get; set; } = new();
}
