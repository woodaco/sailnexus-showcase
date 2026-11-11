using SailNexus.DTOs.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

public interface IDealAnalysisEngine
{
    /// <summary>
    /// Compute the 0-100 deal score for a boat using segment trends, price
    /// history, blue-water rating, and equipment. Returns the score plus an
    /// attribution <see cref="ScoreBasis"/> describing which inputs were
    /// available and which segment row was consulted. Never throws on
    /// missing data — instead populates <see cref="ScoreBasis.AvailableInputs"/>
    /// with the inputs that did contribute.
    /// This is the canonical, segment-aware path. Prefer it over
    /// <see cref="CalculateDealScore"/> wherever an async context exists.
    /// </summary>
    Task<(decimal Score, ScoreBasis Basis)> CalculateDealScoreAsync(BoatListing boat, CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch variant of <see cref="CalculateDealScoreAsync"/>. Loads every
    /// boat's MarketTrend segment row in a single round-trip and then runs
    /// the same per-boat scoring against the prefetched segments. Callers
    /// rendering grids of recommendations / deals / search results MUST use
    /// this path — calling the single-boat version in a loop triggers an
    /// O(N) MarketTrend fan-out that was the primary cost driver behind
    /// /api/recommendations/personalized's 50s baseline.
    /// </summary>
    Task<IReadOnlyDictionary<int, (decimal Score, ScoreBasis Basis)>> CalculateDealScoresAsync(
        IReadOnlyCollection<BoatListing> boats,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Synchronous heuristic-only deal score for legacy in-memory scoring loops
    /// (LINQ selects in <see cref="Concrete.RecommendationEngine"/>, seeders).
    /// Does NOT consult the MarketTrends segment table — uses fixed price-per-foot
    /// thresholds and immediately-available navigation properties on the boat.
    /// New callers in async contexts should use <see cref="CalculateDealScoreAsync"/>.
    /// </summary>
    decimal CalculateDealScore(BoatListing boat);

    Task<DealAnalysisResult> GenerateDealAnalysisAsync(BoatListing boat, CancellationToken cancellationToken = default);

    /// <summary>
    /// DB-bound phase of <see cref="GenerateDealAnalysisAsync"/>: computes
    /// score, $/ft, vs-market %, and recent-price-drop fields. Does NOT call
    /// the LLM. Used by batch consumers (e.g. /app/deals) that drive the LLM
    /// narrative step concurrently via
    /// <see cref="PopulateNarrativeAsync"/> while keeping the DbContext-bound
    /// work sequential.
    /// </summary>
    Task<DealAnalysisResult> GenerateDealAnalysisSkeletonAsync(BoatListing boat, CancellationToken cancellationToken = default);

    /// <summary>
    /// LLM-bound phase of <see cref="GenerateDealAnalysisAsync"/>: populates
    /// <see cref="DealAnalysisResult.Analysis"/> by prompting the configured
    /// LLM (or returning the deterministic fallback narrative on
    /// timeout/error/E2E env). Does not touch the DbContext, so callers may
    /// fan this step out across the batch with Task.WhenAll.
    /// </summary>
    Task PopulateNarrativeAsync(BoatListing boat, DealAnalysisResult result, CancellationToken cancellationToken = default);
}