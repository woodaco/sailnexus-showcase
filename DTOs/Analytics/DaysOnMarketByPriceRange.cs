namespace SailNexus.DTOs.Analytics;

public class DaysOnMarketByPriceRange
{
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public decimal AverageDays { get; set; }
    public int Count { get; set; }
}
