using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Clusters;
using SailNexus.DTOs.Common;
using SailNexus.Models.Discovery;
using SailNexus.Services.Semantic.Sub;

namespace SailNexus.Controllers.Clusters;

/// <summary>
/// Public (JWT-authenticated, non-admin) read surface for the clustering
/// subsystem. Powers /app/market-map's segment rail, the
/// "similar boats" panel on the boat detail page, and per-segment
/// landing pages.
///
/// All endpoints proxy to <see cref="IClusterAdminService"/>'s read
/// methods but project to a leaner public DTO and skip admin-only
/// fields (TriggeredByUserId, audit timestamps, etc.).
/// </summary>
[ApiController]
[Route("api/clusters")]
[Authorize]
public sealed class ClusterPublicController : ControllerBase
{
    private readonly IClusterAdminService _clusters;
    private readonly SailboatNexusContext _context;

    public ClusterPublicController(
        IClusterAdminService clusters,
        SailboatNexusContext context)
    {
        _clusters = clusters;
        _context = context;
    }

    public sealed record SegmentDto(
        string Key,
        string Label,
        int Size,
        decimal CoherenceScore,
        decimal? CentroidPriceP50,
        string? MarketCategory,
        bool IsOutlier);

    public sealed record SegmentListingDto(
        int Id,
        string Title,
        string? Url,
        decimal? Price,
        int? Year,
        decimal? Length,
        string? Make,
        string? Model,
        decimal SimilarityScore,
        decimal? PriceResidual);

    public sealed record SegmentInsightsDto(
        string ClusterKey,
        decimal? PriceMomentum30dPercent,
        decimal? PriceMomentum60dPercent,
        decimal? PriceMomentum90dPercent,
        IReadOnlyList<DominantFeatureDto> DominantFeatures,
        IReadOnlyList<SegmentListingDto> TopDeals);

    [HttpGet("segments")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SegmentDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SegmentDto>>>> ListSegments(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string sort = "size",
        CancellationToken ct = default)
    {
        var paged = await _clusters.ListClustersAsync(
            new ClusterListQuery(null, page, pageSize, sort, null), ct);

        var segments = paged.Items
            .Where(c => !c.IsOutlier)
            .Select(c => new SegmentDto(
                c.Key,
                string.IsNullOrWhiteSpace(c.Label) ? c.Key : c.Label,
                c.Size,
                c.CoherenceScore,
                c.CentroidPriceP50,
                c.MarketCategory,
                c.IsOutlier))
            .ToList();
        return Ok(ApiResponse<IReadOnlyList<SegmentDto>>.Ok(segments));
    }

    [HttpGet("{clusterKey}/listings")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SegmentListingDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SegmentListingDto>>>> ListListings(
        string clusterKey,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string sort = "similarity",
        CancellationToken ct = default)
    {
        var paged = await _clusters.GetMembersAsync(
            clusterKey,
            new MemberListQuery(page, pageSize, sort),
            null,
            ct);
        if (paged.Items.Count == 0 && paged.TotalCount == 0)
        {
            // Distinguish "no such cluster" from "empty cluster" by re-checking.
            var exists = await _clusters.GetClusterByKeyAsync(clusterKey, null, ct);
            if (exists is null) return NotFound(ApiResponse<IReadOnlyList<SegmentListingDto>>.NotFound($"Cluster '{clusterKey}' not found."));
        }
        return Ok(ApiResponse<IReadOnlyList<SegmentListingDto>>.Ok(paged.Items.Select(MapMember).ToList()));
    }

    [HttpGet("{clusterKey}/insights")]
    [ProducesResponseType(typeof(ApiResponse<SegmentInsightsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<SegmentInsightsDto>>> GetInsights(
        string clusterKey,
        CancellationToken ct = default)
    {
        var insights = await _clusters.GetInsightsAsync(clusterKey, null, ct);
        if (insights is null) return NotFound(ApiResponse<SegmentInsightsDto>.NotFound($"Cluster '{clusterKey}' not found."));
        return Ok(ApiResponse<SegmentInsightsDto>.Ok(new SegmentInsightsDto(
            insights.ClusterKey,
            insights.PriceMomentum30dPercent,
            insights.PriceMomentum60dPercent,
            insights.PriceMomentum90dPercent,
            insights.DominantFeatures,
            insights.TopDeals.Select(MapMember).ToList())));
    }

    /// <summary>
    /// "Boats like this" — given a boat listing id, find its active
    /// cluster and return the other top-K members ordered by similarity
    /// score, with the requesting boat excluded. Returns an empty list
    /// (200) when no clustering has run yet or the boat isn't in any active
    /// cluster — "no similar boats" is an empty result, not an error, so the
    /// SPA renders an empty/hidden section rather than a scary error toast.
    /// </summary>
    [HttpGet("similar/{boatListingId:int}")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SegmentListingDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SegmentListingDto>>>> GetSimilarBoats(
        int boatListingId,
        [FromQuery] int limit = 6,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 24);

        var empty = (IReadOnlyList<SegmentListingDto>)Array.Empty<SegmentListingDto>();

        // Find the cluster that contains this boat in the current active
        // analysis. Soft-deleted/outlier listings are excluded.
        var activeAnalysisId = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.IsActiveAnalysis
                && r.AnalysisType == Models.SemanticIntelligence.SemanticAnalysisType.Clustering)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(ct);
        if (activeAnalysisId is null) return Ok(ApiResponse<IReadOnlyList<SegmentListingDto>>.Ok(empty));

        var clusterKey = await _context.SemanticClusterItems
            .AsNoTracking()
            .Where(i => i.BoatListingId == boatListingId
                && !i.IsOutlier
                && i.SemanticCluster != null
                && i.SemanticCluster.SemanticAnalysisResultId == activeAnalysisId)
            .Select(i => i.SemanticCluster!.ClusterKey)
            .FirstOrDefaultAsync(ct);
        if (clusterKey is null) return Ok(ApiResponse<IReadOnlyList<SegmentListingDto>>.Ok(empty));

        var paged = await _clusters.GetMembersAsync(
            clusterKey,
            new MemberListQuery(1, limit + 1, "similarity"),
            activeAnalysisId,
            ct);

        var members = paged.Items
            .Where(m => m.BoatListingId != boatListingId)
            .Take(limit)
            .Select(MapMember)
            .ToList();
        return Ok(ApiResponse<IReadOnlyList<SegmentListingDto>>.Ok(members));
    }

    private static SegmentListingDto MapMember(ClusterMemberDto m) => new(
        m.Id,
        m.Title,
        m.Url,
        m.Price,
        m.Year,
        m.Length,
        m.Make,
        m.Model,
        m.SimilarityScore,
        m.PriceResidual);

    // ── Segment subscriptions ─────────────────────────────────────────

    public sealed record SubscriptionDto(int Id, string ClusterKey, DateTime CreatedAt, DateTime? LastDigestSentAt);

    private string CurrentAspNetUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    /// <summary>
    /// Follow a segment — idempotent on (user, clusterKey). Returns 404 if
    /// the cluster doesn't exist in the active analysis, 401 if the
    /// principal is missing, and 200 with the row otherwise.
    /// </summary>
    [HttpPost("{clusterKey}/follow")]
    [ProducesResponseType(typeof(ApiResponse<SubscriptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<SubscriptionDto>>> Follow(
        string clusterKey,
        CancellationToken ct)
    {
        var userId = CurrentAspNetUserId;
        if (string.IsNullOrEmpty(userId)) return Unauthorized(ApiResponse<SubscriptionDto>.Unauthorized());

        var exists = await _clusters.GetClusterByKeyAsync(clusterKey, null, ct);
        if (exists is null) return NotFound(ApiResponse<SubscriptionDto>.NotFound($"Cluster '{clusterKey}' not found."));

        var existing = await _context.SegmentSubscriptions
            .FirstOrDefaultAsync(s => s.AspNetUserId == userId && s.ClusterKey == clusterKey, ct);
        if (existing is not null)
        {
            // Re-activate if soft-deactivated, otherwise no-op.
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                await _context.SaveChangesAsync(ct);
            }
            return Ok(ApiResponse<SubscriptionDto>.Ok(new SubscriptionDto(existing.Id, existing.ClusterKey, existing.CreatedAt, existing.LastDigestSentAt)));
        }

        var row = new SegmentSubscription
        {
            AspNetUserId = userId,
            ClusterKey = clusterKey,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        await _context.SegmentSubscriptions.AddAsync(row, ct);
        await _context.SaveChangesAsync(ct);
        return Ok(ApiResponse<SubscriptionDto>.Ok(new SubscriptionDto(row.Id, row.ClusterKey, row.CreatedAt, row.LastDigestSentAt)));
    }

    /// <summary>Unfollow — soft-disable so digest history survives a toggle.</summary>
    [HttpDelete("{clusterKey}/follow")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Unfollow(
        string clusterKey,
        CancellationToken ct)
    {
        var userId = CurrentAspNetUserId;
        if (string.IsNullOrEmpty(userId)) return Unauthorized(ApiResponse<object>.Unauthorized());

        var row = await _context.SegmentSubscriptions
            .FirstOrDefaultAsync(s => s.AspNetUserId == userId && s.ClusterKey == clusterKey, ct);
        if (row is null || !row.IsActive) return NoContent();

        row.IsActive = false;
        await _context.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>List the calling user's active subscriptions.</summary>
    [HttpGet("subscriptions/mine")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SubscriptionDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SubscriptionDto>>>> ListMine(CancellationToken ct)
    {
        var userId = CurrentAspNetUserId;
        if (string.IsNullOrEmpty(userId)) return Unauthorized(ApiResponse<IReadOnlyList<SubscriptionDto>>.Unauthorized());

        var rows = await _context.SegmentSubscriptions
            .AsNoTracking()
            .Where(s => s.AspNetUserId == userId && s.IsActive)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SubscriptionDto(s.Id, s.ClusterKey, s.CreatedAt, s.LastDigestSentAt))
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<SubscriptionDto>>.Ok(rows));
    }
}
