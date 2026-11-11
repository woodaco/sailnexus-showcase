namespace SailNexus.DTOs.Boats;

/// <summary>
/// Real LLM-generated narrative comparison of 2–5 boat listings. Produced by
/// <see cref="SailNexus.Engines.Abstract.ILLMEngine"/> from each boat's
/// structured specs plus the computed best/worst/average metrics — this is the
/// genuine "AI Comparison Analysis" shown on the comparison page (it replaced a
/// hardcoded client-side placeholder string). On LLM unavailability the endpoint
/// returns an error rather than a fabricated narrative.
/// </summary>
public class BoatListingComparisonAnalysis
{
    /// <summary>
    /// Multi-paragraph prose comparing the boats across price, value, size,
    /// capability, condition, and intended use. Plain text with paragraph breaks.
    /// </summary>
    public string Analysis { get; set; } = string.Empty;

    /// <summary>
    /// One-to-two sentence verdict naming which listing represents the best
    /// overall choice and why.
    /// </summary>
    public string RecommendedChoice { get; set; } = string.Empty;

    /// <summary>
    /// The listing ID the model recommends, when it maps cleanly to one of the
    /// compared boats; null when the recommendation is conditional.
    /// </summary>
    public int? RecommendedListingId { get; set; }

    /// <summary>
    /// Short bullet-style differentiators the buyer should weigh (e.g.
    /// "Hull #2 is 8 years newer", "Hull #1 has the lowest price-per-foot").
    /// </summary>
    public List<string> KeyDifferentiators { get; set; } = new();

    /// <summary>
    /// UTC timestamp the analysis was generated.
    /// </summary>
    public DateTime GeneratedAt { get; set; }
}
