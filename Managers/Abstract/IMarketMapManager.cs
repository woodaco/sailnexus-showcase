using SailNexus.DTOs.Common;
using SailNexus.DTOs.MarketMap;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Read + write surface for the Market Map feature. Replaces ad-hoc calls
/// into the legacy <c>SemanticIntelligenceManager</c> god class for everything
/// the user-facing /app/market-map page consumes. (T-0688 finished the kill:
/// the god class is now <see cref="SailNexus.Managers.Abstract.Semantic"/>.)
/// </summary>
public interface IMarketMapManager
{
    /// <summary>
    /// Paged + filtered list of clusters in the currently active analysis.
    /// Each row carries up to 50 sample points so the headline scatter
    /// renders in one round-trip.
    /// </summary>
    Task<PagedResult<MarketSegmentSummaryDto>> GetSegmentsAsync(
        SegmentSearchQuery query,
        CancellationToken cancellationToken);

    /// <summary>
    /// One cluster with full centroid + distribution buckets + representative
    /// items + ranked outliers. 404 (returns null) if no such segment in the
    /// active analysis.
    /// </summary>
    Task<SegmentDetailDto?> GetSegmentDetailAsync(
        string segmentId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Paged boats inside a segment, with PriceResidual for outlier ranking.
    /// </summary>
    Task<PagedResult<SegmentBoatDto>> GetSegmentBoatsAsync(
        string segmentId,
        int page,
        int pageSize,
        bool outliersFirst,
        CancellationToken cancellationToken);

    /// <summary>
    /// Which cluster does this boat sit in, in the currently active analysis?
    /// Null if the boat hasn't been clustered yet.
    /// </summary>
    Task<BoatSegmentDto?> GetBoatSegmentAsync(
        int boatListingId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Nearest neighbors of a boat. Backed by cluster membership + cosine
    /// similarity within the active analysis. Cross-segment neighbors are
    /// surfaced with <c>SharedSegmentId == null</c>.
    /// </summary>
    Task<IReadOnlyList<NearestNeighborDto>> GetNearestNeighborsAsync(
        int boatListingId,
        int limit,
        CancellationToken cancellationToken);

    /// <summary>
    /// Aggregates the user's favorites by segment for the Your Match rail.
    /// </summary>
    Task<IReadOnlyList<FavoriteSegmentDto>> GetFavoriteSegmentsAsync(
        int userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Top-N underpriced boats in the user's favorite segments — best-deals
    /// surface on the Your Match rail.
    /// </summary>
    Task<IReadOnlyList<SegmentBoatDto>> GetFavoriteOutliersAsync(
        int userId,
        int limit,
        CancellationToken cancellationToken);

    /// <summary>
    /// Trigger a re-clustering run. Writes a SemanticConfigChangeAudit row,
    /// enqueues a Hangfire job, and returns the analysis id the frontend
    /// should subscribe to on SemanticIntelligenceHub for live progress.
    /// Idempotent within the 30s TTL: a double-click returns the first run's
    /// AnalysisId.
    /// </summary>
    Task<ReclusterResponse> TriggerReclusterAsync(
        ReclusterRequest request,
        string? aspNetUserId,
        CancellationToken cancellationToken);
}
