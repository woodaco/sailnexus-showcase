using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Boats;

/// <summary>
/// Deal-score analysis surface: single-listing detailed analysis, batched
/// analysis for the /app/deals page, and the top-deals leaderboard.
/// Extracted from the IBoatListingsManager god-interface as part of
/// T-0688 (Wave G).
/// </summary>
public interface IBoatListingDealAnalysisManager
{
    Task<DealAnalysisResult> GetDealAnalysisAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Resolves deal analysis for a batch of listing ids in a single DB
    /// roundtrip. Replaces the per-listing N+1 fan-out previously used by
    /// /app/deals. The controller is responsible for the (single) auth /
    /// subscription-tier check and passes the result through
    /// <paramref name="tierAllowed"/>; when <c>false</c> every item is
    /// marked <see cref="DTOs.Boats.DealAnalysisAccessStatus.DeniedTier"/>
    /// without computing any analysis.
    /// </summary>
    Task<DealAnalysisBatchResponse> GetDealAnalysesBatchAsync(
        IEnumerable<int> listingIds,
        bool tierAllowed,
        CancellationToken ct = default);

    /// <summary>
    /// Top-N active listings ranked by the persisted
    /// <see cref="Models.Listings.BoatListing.DealScore"/>. Avoids the N+1
    /// pattern of computing deal analysis per listing for the leaderboard.
    /// </summary>
    Task<List<TopDealDto>> GetTopDealsAsync(int limit = 20, decimal? minScore = null, CancellationToken ct = default);
}
