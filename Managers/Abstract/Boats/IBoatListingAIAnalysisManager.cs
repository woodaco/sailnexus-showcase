using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// LLM-driven per-listing analysis surface: condition, negotiation
/// strategy, authenticity. Extracted from the IBoatListingsManager
/// god-interface as part of T-0688 (Wave G).
/// </summary>
public interface IBoatListingAIAnalysisManager
{
    Task<BoatConditionAnalysis> AnalyzeBoatConditionAsync(int id, List<string>? imageUrls, string? description, CancellationToken ct = default);

    Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(int id, decimal? marketValue, CancellationToken ct = default);

    Task<ListingAuthenticityScore> CheckListingAuthenticityAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Generates a real LLM-authored side-by-side comparison narrative for 2–5
    /// listings, anchored on each boat's structured specs and the computed
    /// best/worst metrics. Throws <see cref="ArgumentException"/> for an invalid
    /// boat count or unknown IDs, and <see cref="InvalidOperationException"/>
    /// when the LLM is unavailable or returns an unusable response.
    /// </summary>
    Task<BoatListingComparisonAnalysis> GenerateComparisonAnalysisAsync(IReadOnlyList<int> boatIds, CancellationToken ct = default);
}
