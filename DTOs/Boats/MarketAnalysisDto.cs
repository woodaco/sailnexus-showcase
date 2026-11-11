namespace SailNexus.DTOs.Boats;

public class MarketAnalysisDto
{
    public string MarketPosition { get; set; } = "at"; // below, at, above

    /// <summary>
    /// Real value-for-money score 1-10 based on segment percentile or live
    /// comparables. Null when we genuinely lack data — never a neutral
    /// "5" stand-in. Inspect <see cref="PriceScoreBasis"/> for status.
    /// </summary>
    public decimal? PriceScore { get; set; }

    public string DemandLevel { get; set; } = "medium"; // low, medium, high
    public int? TimeOnMarket { get; set; }
    public int SimilarListings { get; set; }
    public decimal? AverageMarketPrice { get; set; }
    public List<PriceHistoryEntryDto> PriceHistory { get; set; } = new();
    public decimal? InvestmentPotential { get; set; }

    /// <summary>
    /// Likelihood-of-quick-sale score 1-10. Null when underlying segment
    /// + activity data is insufficient. Inspect <see cref="LiquidityScoreBasis"/>.
    /// </summary>
    public decimal? LiquidityScore { get; set; }

    /// <summary>Attribution for <see cref="PriceScore"/>.</summary>
    public ScoreBasis PriceScoreBasis { get; set; } = new();

    /// <summary>Attribution for <see cref="LiquidityScore"/>.</summary>
    public ScoreBasis LiquidityScoreBasis { get; set; } = new();
}
