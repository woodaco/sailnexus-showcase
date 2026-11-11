using System.Collections.Generic;

namespace SailNexus.DTOs.Boats;

public class DealAnalysisResult
{
    public int BoatId { get; set; }
    public decimal DealScore { get; set; }
    public decimal PricePerFoot { get; set; }
    public decimal PriceVsMarket { get; set; }
    public decimal PriceChangePercent { get; set; }
    public bool HasRecentPriceReduction { get; set; }

    /// <summary>
    /// Days the listing has been on the market, derived from
    /// <c>BoatListing.FirstSeenDate</c>. Drives the "Days on Market" score
    /// factor and badge in the deal-explanation panel.
    /// </summary>
    public int DaysOnMarket { get; set; }

    /// <summary>
    /// Segment price distribution (avg/median/min/max + sample size +
    /// price-position percentile) the deal score was measured against.
    /// <see cref="MarketComparison.SampleSize"/> is 0 when no comparable
    /// segment exists, which the SPA treats as "hide the comparison card".
    /// </summary>
    public MarketComparison MarketComparison { get; set; } = new();

    public string Analysis { get; set; } = "";

    /// <summary>
    /// Structured "why it's a deal" bullets derived from the computed deal
    /// metrics (price-vs-market, age, price reductions, equipment, segment
    /// position). Always populated, never LLM-dependent.
    /// </summary>
    public List<string> Strengths { get; set; } = new();

    /// <summary>Structured risk bullets — the mirror image of <see cref="Strengths"/>.</summary>
    public List<string> Concerns { get; set; } = new();

    /// <summary>One-line buyer recommendation keyed on the deal score and leverage.</summary>
    public string Recommendation { get; set; } = "";

    public DateTime GeneratedAt { get; set; }

    /// <summary>
    /// Attribution for <see cref="DealScore"/>: which inputs were used,
    /// segment key, sample size, and as-of timestamp. Always populated by
    /// <see cref="Engines.Concrete.DealAnalysisEngine.CalculateDealScore"/>.
    /// </summary>
    public ScoreBasis DealScoreBasis { get; set; } = new();
}

/// <summary>
/// Segment price distribution for a deal analysis. Mirrors the frontend
/// <c>MarketComparisonData</c> interface (camelCase on the wire).
/// </summary>
public class MarketComparison
{
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }

    /// <summary>Number of comparable active listings the distribution was built from.</summary>
    public int SampleSize { get; set; }

    /// <summary>
    /// Where this boat's price sits within the segment's [min, max] band,
    /// 0 (cheapest) – 100 (most expensive). Drives the "Market Position"
    /// factor and the price-position bar.
    /// </summary>
    public decimal Percentile { get; set; }
}
