using PriceRange = SailNexus.DTOs.Boats.PriceRange;

namespace SailNexus.DTOs.Market;

public sealed class MarketContext
{
    public int TotalListings { get; init; }
    public decimal AveragePrice { get; init; }
    public decimal MedianPrice { get; init; }
    public PriceRange PriceRange { get; init; } = new();
    public int AverageDaysOnMarket { get; init; }

    public decimal? PriceChangePct30d { get; init; }
    public decimal? PriceChangePct90d { get; init; }
    public decimal? InventoryChangePct30d { get; init; }
    public int? PriceDropsLast30d { get; init; }
    public decimal? SalesVelocityPerMonth { get; init; }

    public IReadOnlyList<TopLocationStat> TopLocations { get; init; } = Array.Empty<TopLocationStat>();
    public IReadOnlyList<TopMakeModelStat> TopMakeModels { get; init; } = Array.Empty<TopMakeModelStat>();
    public MarketDemandBreakdown Demand { get; init; } = new();

    public string? Verdict { get; init; }
    public decimal? HotnessScore { get; init; }
    public string? Headline { get; init; }
    public string? Summary { get; init; }
    public IReadOnlyList<string> Insights { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> BuyingTips { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> RedFlags { get; init; } = Array.Empty<string>();
    public string? BestBuyingWindow { get; init; }
    public string? SeasonalInsights { get; init; }
    public string? InventoryLevel { get; init; }
    public string? DemandIndicators { get; init; }
    public string? MarketTrend { get; init; }
    public IReadOnlyList<string> Caveats { get; init; } = Array.Empty<string>();
    public decimal? Confidence { get; init; }
    public IReadOnlyList<NarrativeSource> Sources { get; init; } = Array.Empty<NarrativeSource>();

    public MarketContextStatus Status { get; init; } = MarketContextStatus.Ok;
    public DateTime ComputedAtUtc { get; init; } = DateTime.UtcNow;
    public string? SegmentKey { get; init; }
}
