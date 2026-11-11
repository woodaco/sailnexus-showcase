namespace SailNexus.DTOs.Market;

public sealed record MarketNarrative(
    string Verdict,
    decimal? HotnessScore,
    string? Headline,
    string? Summary,
    IReadOnlyList<string> Insights,
    IReadOnlyList<string> BuyingTips,
    IReadOnlyList<string> RedFlags,
    string? BestBuyingWindow,
    string? SeasonalFactors,
    string? InventoryLevelLabel,
    string? DemandIndicatorsLabel,
    string? PriceTrendLabel,
    IReadOnlyList<string> Caveats,
    decimal? Confidence,
    IReadOnlyList<NarrativeSource> Sources)
{
    public static MarketNarrative InsufficientData(string headline) => new(
        Verdict: "insufficient_data",
        HotnessScore: null,
        Headline: headline,
        Summary: null,
        Insights: Array.Empty<string>(),
        BuyingTips: Array.Empty<string>(),
        RedFlags: Array.Empty<string>(),
        BestBuyingWindow: null,
        SeasonalFactors: null,
        InventoryLevelLabel: null,
        DemandIndicatorsLabel: null,
        PriceTrendLabel: null,
        Caveats: Array.Empty<string>(),
        Confidence: 0,
        Sources: Array.Empty<NarrativeSource>());
}
