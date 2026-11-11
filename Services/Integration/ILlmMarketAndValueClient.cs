using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Market;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Integration;

/// <summary>
/// Narrow Python-LLM client for boat-market reasoning: market-context
/// narrative, value estimation, negotiation strategy, listing authenticity.
/// Split out of the old god IPythonLlmClient (T-0688 Wave C).
/// </summary>
public interface ILlmMarketAndValueClient
{
    /// <summary>
    /// Generate a grounded market-context narrative. The caller supplies
    /// pre-computed statistics from the database; the LLM interprets and
    /// enriches with optional web/market tool calls. Returns null when the
    /// Python service is unavailable so callers can fall back to stats-only.
    /// </summary>
    Task<MarketNarrative?> GenerateMarketContextNarrativeAsync(
        MarketStatistics statistics,
        MarketQuery filters,
        IReadOnlyList<BoatListing>? recentTopListings,
        CancellationToken cancellationToken);

    Task<MarketValueEstimateResult> EstimateMarketValueAsync(BoatListing boat, List<BoatListing> comparables, CancellationToken cancellationToken = default);

    Task<NegotiationStrategy> GenerateNegotiationStrategyAsync(BoatListing boat, decimal marketValue, CancellationToken cancellationToken = default);

    Task<ListingAuthenticityScore> VerifyListingAuthenticityAsync(BoatListing boat, CancellationToken cancellationToken = default);
}
