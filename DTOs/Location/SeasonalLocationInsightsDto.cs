using SailNexus.Models.Enums;

namespace SailNexus.DTOs.Location;

/// <summary>
/// Seasonal insights for a location's boat market
/// </summary>
public class SeasonalLocationInsightsDto
{
    public string Location { get; set; } = "";
    public Season CurrentSeason { get; set; }
    public decimal SeasonalDemandMultiplier { get; set; } = 1.0m;
    public decimal SeasonalPriceVariance { get; set; }

    // Buying timing recommendations
    public Season BestBuyingSeason { get; set; }
    public List<string> BestBuyingMonths { get; set; } = new();
    public Season WorstBuyingSeason { get; set; }
    public string CurrentSeasonAdvice { get; set; } = "";
    public List<string> Advice { get; set; } = new();
    public string Description { get; set; } = "";

    // Detailed seasonal trends
    public List<SeasonalTrendDto> SeasonalTrends { get; set; } = new();

    // Additional considerations
    public List<string> WeatherConsiderations { get; set; } = new();
    public List<string> MarketTimingTips { get; set; } = new();
}

/// <summary>
/// Seasonal trend data for a specific season
/// </summary>
public class SeasonalTrendDto
{
    public Season Season { get; set; }
    public decimal DemandMultiplier { get; set; }
    public decimal AveragePriceChange { get; set; }
    public int AverageInventory { get; set; }
    public decimal AverageDaysOnMarket { get; set; }
    public string Description { get; set; } = "";
}
