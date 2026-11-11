namespace SailNexus.DTOs.Boats;

/// <summary>
/// Deterministic, data-driven SWOT analysis for a single boat listing.
/// Built from real listing/market signals via <see cref="SailNexus.Services.Recommendations.ISwotBuilder"/>.
/// Each list is capped at 5 items.
/// </summary>
public sealed class SwotAnalysis
{
    public List<string> Strengths { get; init; } = new();
    public List<string> Weaknesses { get; init; } = new();
    public List<string> Opportunities { get; init; } = new();
    public List<string> Threats { get; init; } = new();
}
