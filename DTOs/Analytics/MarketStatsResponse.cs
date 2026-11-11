
namespace SailNexus.DTOs.Analytics;

public class MarketStatsResponse
{
    public int TotalListings { get; set; }

    public decimal AvgPrice { get; set; }

    public decimal MedianPrice { get; set; }

    public decimal PriceChange { get; set; }

    public int NewListings { get; set; }

    public int AvgDaysOnMarket { get; set; }

    public List<TopMake> TopMakes { get; set; } = new();

    public List<PriceDistributionBucket> PriceRanges { get; set; } = new();

    public List<RegionData> RegionData { get; set; } = new();

    public List<MonthlyMarketTrend> PriceHistory { get; set; } = new();

    public List<MarketInsight> Insights { get; set; } = new();
}

public class TopMake
{
    public string Name { get; set; } = string.Empty;

    public int Count { get; set; }

    public decimal AvgPrice { get; set; }

    public decimal Change { get; set; }
}

public class PriceDistributionBucket
{
    public string Range { get; set; } = string.Empty;

    public int Count { get; set; }

    public decimal Percentage { get; set; }
}

public class RegionData
{
    public string Region { get; set; } = string.Empty;

    public int Count { get; set; }

    public decimal AvgPrice { get; set; }
}

public class MonthlyMarketTrend
{
    public string Month { get; set; } = string.Empty;

    public decimal AvgPrice { get; set; }

    public int Listings { get; set; }
}

public class MarketInsight
{
    public string Type { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal Change { get; set; }

    public string Impact { get; set; } = string.Empty;
}