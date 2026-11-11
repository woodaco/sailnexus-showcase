
namespace SailNexus.DTOs.Common;

/// <summary>
/// Result of a market value estimation.
/// Distinguishes between LLM-analyzed values and fallback estimates.
/// </summary>
public class MarketValueEstimateResult
{
    /// <summary>
    /// The estimated market value.
    /// </summary>
    public decimal EstimatedValue { get; set; }

    /// <summary>
    /// True when the value is a fallback estimate (e.g., comparable average or percentage of asking price)
    /// rather than an LLM-analyzed value. Callers and UI should indicate this to users.
    /// </summary>
    public bool IsEstimated { get; set; }

    /// <summary>
    /// Implicit conversion to decimal so callers that only need the value can use it directly.
    /// </summary>
    public static implicit operator decimal(MarketValueEstimateResult result) => result.EstimatedValue;
}
