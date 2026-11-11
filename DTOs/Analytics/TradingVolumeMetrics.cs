
namespace SailNexus.DTOs.Analytics;

public class TradingVolumeMetrics
{
    public int AverageDaysOnMarket { get; set; }

    public int AverageMonthlyListings { get; set; }

    public int AverageMonthlySales { get; set; }

    public decimal AbsorptionRate { get; set; }

    public decimal PriceReductionFrequency { get; set; }
}