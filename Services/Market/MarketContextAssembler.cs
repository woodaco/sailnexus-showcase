using SailNexus.DTOs.Market;
using PriceRange = SailNexus.DTOs.Boats.PriceRange;

namespace SailNexus.Services.Market;

public static class MarketContextAssembler
{
    public static MarketContext Compose(
        MarketStatistics stats,
        MarketNarrative? narrative,
        MarketContextStatus status)
    {
        return new MarketContext
        {
            TotalListings = stats.TotalActiveListings,
            AveragePrice = stats.AveragePrice,
            MedianPrice = stats.MedianPrice,
            PriceRange = new PriceRange
            {
                Min = stats.MinPrice,
                Max = stats.MaxPrice,
                P25 = stats.P25Price,
                P75 = stats.P75Price,
            },
            AverageDaysOnMarket = stats.AverageDaysOnMarket,

            PriceChangePct30d = stats.PriceChangePct30d,
            PriceChangePct90d = stats.PriceChangePct90d,
            InventoryChangePct30d = stats.InventoryChangePct30d,
            PriceDropsLast30d = stats.PriceDropsLast30d,
            SalesVelocityPerMonth = stats.SalesVelocityPerMonth,

            TopLocations = stats.TopLocations,
            TopMakeModels = stats.TopMakeModels,
            Demand = stats.Demand,

            Verdict = narrative?.Verdict,
            HotnessScore = narrative?.HotnessScore,
            Headline = narrative?.Headline,
            Summary = narrative?.Summary,
            Insights = narrative?.Insights ?? Array.Empty<string>(),
            BuyingTips = narrative?.BuyingTips ?? Array.Empty<string>(),
            RedFlags = narrative?.RedFlags ?? Array.Empty<string>(),
            BestBuyingWindow = narrative?.BestBuyingWindow,
            SeasonalInsights = narrative?.SeasonalFactors,
            InventoryLevel = narrative?.InventoryLevelLabel,
            DemandIndicators = narrative?.DemandIndicatorsLabel,
            MarketTrend = narrative?.PriceTrendLabel,
            Caveats = narrative?.Caveats ?? Array.Empty<string>(),
            Confidence = narrative?.Confidence,
            Sources = narrative?.Sources ?? Array.Empty<NarrativeSource>(),

            Status = status,
            ComputedAtUtc = stats.ComputedAtUtc,
            SegmentKey = stats.SegmentKey,
        };
    }

    public static MarketContext InsufficientData(MarketStatistics stats, string headline)
        => Compose(stats, MarketNarrative.InsufficientData(headline), MarketContextStatus.InsufficientData);

    public static MarketContext StatsOnly(MarketStatistics stats)
        => Compose(stats, narrative: null, MarketContextStatus.StatsOnlyNarrativeUnavailable);
}
