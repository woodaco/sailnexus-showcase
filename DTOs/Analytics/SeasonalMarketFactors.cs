
namespace SailNexus.DTOs.Analytics;

public class SeasonalMarketFactors
{
    public string BestTimeToSell { get; set; } = "";

    public string BestTimeToBuy { get; set; } = "";

    public decimal SeasonalPriceVariation { get; set; }

    public string PeakSeason { get; set; } = "";

    public decimal OffSeasonDiscount { get; set; }

    public List<RegionalSeasonalFactor> RegionalVariations { get; set; } = new();
}