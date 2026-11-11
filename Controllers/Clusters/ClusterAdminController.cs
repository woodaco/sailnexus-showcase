using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Clusters;
using SailNexus.DTOs.Common;
using SailNexus.Services.Semantic.Sub;

namespace SailNexus.Controllers.Clusters;

/// <summary>
/// Canonical admin surface for the clustering subsystem. All routes
/// under /api/admin/clusters and gated to admin roles.
/// Read endpoints share the controller with mutation endpoints
/// (relabel, merge, split, recompute-centroid, move-items,
/// mark-outlier, activate/discard analysis, compare-analyses).
/// Reconcile + reindex live on <see cref="ClusterMaintenanceController"/>.
/// </summary>
[ApiController]
[Route("api/admin/clusters")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class ClusterAdminController : ControllerBase
{
    private readonly IClusterAdminService _clusters;
    private readonly IClusterMutationService _mutations;
    private readonly ILogger<ClusterAdminController> _logger;

    public ClusterAdminController(
        IClusterAdminService clusters,
        IClusterMutationService mutations,
        ILogger<ClusterAdminController> logger)
    {
        _clusters = clusters;
        _mutations = mutations;
        _logger = logger;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

    [HttpGet("overview")]
    [ProducesResponseType(typeof(ApiResponse<ClusterOverviewDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ClusterOverviewDto>>> GetOverview(CancellationToken ct)
    {
        var overview = await _clusters.GetOverviewAsync(ct);
        return Ok(ApiResponse<ClusterOverviewDto>.Ok(overview));
    }

    [HttpGet("")]
    [ProducesResponseType(typeof(ApiResponse<PagedClusterResult<ClusterSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedClusterResult<ClusterSummaryDto>>>> ListClusters(
        [FromQuery] int? analysisId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string sort = "size",
        [FromQuery] string? filter = null,
        CancellationToken ct = default)
    {
        var query = new ClusterListQuery(analysisId, page, pageSize, sort, filter);
        var result = await _clusters.ListClustersAsync(query, ct);
        return Ok(ApiResponse<PagedClusterResult<ClusterSummaryDto>>.Ok(result));
    }

    [HttpGet("{clusterKey}")]
    [ProducesResponseType(typeof(ApiResponse<ClusterDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterDetailDto>>> GetCluster(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        var detail = await _clusters.GetClusterByKeyAsync(clusterKey, analysisId, ct);
        return detail is null
            ? NotFound(ApiResponse<ClusterDetailDto>.NotFound($"Cluster '{clusterKey}' not found."))
            : Ok(ApiResponse<ClusterDetailDto>.Ok(detail));
    }

    [HttpGet("{clusterKey}/members")]
    [ProducesResponseType(typeof(ApiResponse<PagedClusterResult<ClusterMemberDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedClusterResult<ClusterMemberDto>>>> GetMembers(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string sort = "similarity",
        CancellationToken ct = default)
    {
        var query = new MemberListQuery(page, pageSize, sort);
        var result = await _clusters.GetMembersAsync(clusterKey, query, analysisId, ct);
        return Ok(ApiResponse<PagedClusterResult<ClusterMemberDto>>.Ok(result));
    }

    [HttpGet("{clusterKey}/quality")]
    [ProducesResponseType(typeof(ApiResponse<ClusterQualityDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterQualityDto>>> GetQuality(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        var quality = await _clusters.GetQualityAsync(clusterKey, analysisId, ct);
        return quality is null
            ? NotFound(ApiResponse<ClusterQualityDto>.NotFound($"Cluster '{clusterKey}' not found."))
            : Ok(ApiResponse<ClusterQualityDto>.Ok(quality));
    }

    [HttpGet("{clusterKey}/history")]
    [ProducesResponseType(typeof(ApiResponse<ClusterLineageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterLineageDto>>> GetHistory(
        string clusterKey,
        CancellationToken ct = default)
    {
        var lineage = await _clusters.GetLineageAsync(clusterKey, ct);
        return lineage is null
            ? NotFound(ApiResponse<ClusterLineageDto>.NotFound($"Cluster '{clusterKey}' not found."))
            : Ok(ApiResponse<ClusterLineageDto>.Ok(lineage));
    }

    [HttpGet("{clusterKey}/insights")]
    [ProducesResponseType(typeof(ApiResponse<ClusterInsightsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterInsightsDto>>> GetInsights(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        var insights = await _clusters.GetInsightsAsync(clusterKey, analysisId, ct);
        return insights is null
            ? NotFound(ApiResponse<ClusterInsightsDto>.NotFound($"Cluster '{clusterKey}' not found."))
            : Ok(ApiResponse<ClusterInsightsDto>.Ok(insights));
    }

    [HttpGet("health")]
    [ProducesResponseType(typeof(ApiResponse<ClusterHealthDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ClusterHealthDto>>> GetHealth(CancellationToken ct)
    {
        var health = await _clusters.GetHealthAsync(ct);
        return Ok(ApiResponse<ClusterHealthDto>.Ok(health));
    }

    [HttpPost("{clusterKey}/relabel")]
    [ProducesResponseType(typeof(ApiResponse<ClusterDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterDetailDto>>> Relabel(
        string clusterKey,
        [FromBody] RelabelRequest request,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Label))
        {
            return BadRequest(ApiResponse<ClusterDetailDto>.ValidationError("label is required"));
        }

        try
        {
            var detail = await _mutations.RelabelAsync(clusterKey, request, CurrentUserId, analysisId, ct);
            return detail is null
                ? NotFound(ApiResponse<ClusterDetailDto>.NotFound($"Cluster '{clusterKey}' not found."))
                : Ok(ApiResponse<ClusterDetailDto>.Ok(detail));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ClusterDetailDto>.ValidationError(ex.Message));
        }
    }

    public sealed record MergeRequest(string IntoClusterKey);
    public sealed record MarkOutlierRequest(bool IsOutlier);
    public sealed record SplitBody(string Algorithm = "kmeans", int K = 2, int RandomSeed = 42);

    [HttpPost("{clusterKey}/suggest-label")]
    [ProducesResponseType(typeof(ApiResponse<SailNexus.Services.Python.ClusterLabelSuggestionsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<SailNexus.Services.Python.ClusterLabelSuggestionsDto>>> SuggestLabel(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        var result = await _clusters.SuggestLabelAsync(clusterKey, analysisId, ct);
        if (result is null)
        {
            return StatusCode(503, ApiResponse<SailNexus.Services.Python.ClusterLabelSuggestionsDto>.ServiceUnavailable("Label suggestion unavailable — Python service down or cluster missing"));
        }
        return Ok(ApiResponse<SailNexus.Services.Python.ClusterLabelSuggestionsDto>.Ok(result));
    }

    [HttpPost("{clusterKey}/split")]
    [ProducesResponseType(typeof(ApiResponse<SplitResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<SplitResult>>> Split(
        string clusterKey,
        [FromBody] SplitBody body,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        if (body is null)
        {
            return BadRequest(ApiResponse<SplitResult>.ValidationError("body is required"));
        }
        try
        {
            var req = new SplitRequest(body.Algorithm, body.K, body.RandomSeed);
            var result = await _mutations.SplitAsync(clusterKey, req, CurrentUserId, analysisId, ct);
            return result is null
                ? NotFound(ApiResponse<SplitResult>.NotFound($"Cluster '{clusterKey}' not found."))
                : Ok(ApiResponse<SplitResult>.Ok(result));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<SplitResult>.ValidationError(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(503, ApiResponse<SplitResult>.ServiceUnavailable(ex.Message));
        }
    }

    [HttpPost("{clusterKey}/recompute-centroid")]
    [ProducesResponseType(typeof(ApiResponse<ResyncResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<ResyncResult>>> RecomputeCentroid(
        string clusterKey,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _mutations.RecomputeCentroidAsync(clusterKey, CurrentUserId, analysisId, ct);
            return result is null
                ? NotFound(ApiResponse<ResyncResult>.NotFound($"Cluster '{clusterKey}' not found."))
                : Ok(ApiResponse<ResyncResult>.Ok(result));
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(503, ApiResponse<ResyncResult>.ServiceUnavailable(ex.Message));
        }
    }

    [HttpPost("{clusterKey}/merge")]
    [ProducesResponseType(typeof(ApiResponse<ClusterDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<ClusterDetailDto>>> Merge(
        string clusterKey,
        [FromBody] MergeRequest request,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.IntoClusterKey))
        {
            return BadRequest(ApiResponse<ClusterDetailDto>.ValidationError("intoClusterKey is required"));
        }
        try
        {
            var detail = await _mutations.MergeAsync(clusterKey, request.IntoClusterKey,
                CurrentUserId, analysisId, ct);
            return detail is null
                ? NotFound(ApiResponse<ClusterDetailDto>.NotFound($"Cluster '{clusterKey}' not found."))
                : Ok(ApiResponse<ClusterDetailDto>.Ok(detail));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ClusterDetailDto>.ValidationError(ex.Message));
        }
    }

    [HttpPost("{clusterKey}/items/move")]
    [ProducesResponseType(typeof(ApiResponse<MoveItemsResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<MoveItemsResult>>> MoveItems(
        string clusterKey,
        [FromBody] MoveItemsRequest request,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        if (request is null || request.ItemIds is null || request.ItemIds.Count == 0
            || string.IsNullOrWhiteSpace(request.TargetClusterKey))
        {
            return BadRequest(ApiResponse<MoveItemsResult>.ValidationError("itemIds and targetClusterKey are required"));
        }
        try
        {
            var result = await _mutations.MoveItemsAsync(clusterKey, request, CurrentUserId, analysisId, ct);
            return result is null
                ? NotFound(ApiResponse<MoveItemsResult>.NotFound($"Cluster '{clusterKey}' not found."))
                : Ok(ApiResponse<MoveItemsResult>.Ok(result));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<MoveItemsResult>.ValidationError(ex.Message));
        }
    }

    [HttpPost("{clusterKey}/items/{itemId:int}/mark-outlier")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkItemOutlier(
        string clusterKey,
        int itemId,
        [FromBody] MarkOutlierRequest? request,
        [FromQuery] int? analysisId = null,
        CancellationToken ct = default)
    {
        var isOutlier = request?.IsOutlier ?? true;
        var ok = await _mutations.MarkItemOutlierAsync(clusterKey, itemId, isOutlier, CurrentUserId, analysisId, ct);
        return ok ? NoContent() : NotFound();
    }

    [HttpGet("analyses")]
    [ProducesResponseType(typeof(ApiResponse<PagedClusterResult<AnalysisSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<PagedClusterResult<AnalysisSummaryDto>>>> ListAnalyses(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _clusters.ListAnalysesAsync(page, pageSize, ct);
        return Ok(ApiResponse<PagedClusterResult<AnalysisSummaryDto>>.Ok(result));
    }

    [HttpPost("analyses/{analysisId:int}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ActivateAnalysis(int analysisId, CancellationToken ct)
    {
        try
        {
            var ok = await _mutations.ActivateAnalysisAsync(analysisId, CurrentUserId, ct);
            return ok ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
    }

    [HttpPost("analyses/{analysisId:int}/discard")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DiscardAnalysis(int analysisId, CancellationToken ct)
    {
        try
        {
            var ok = await _mutations.DiscardAnalysisAsync(analysisId, CurrentUserId, ct);
            return ok ? NoContent() : NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.ValidationError(ex.Message));
        }
    }

    [HttpPost("analyses/compare")]
    [ProducesResponseType(typeof(ApiResponse<AnalysisDiffDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<AnalysisDiffDto>>> CompareAnalyses(
        [FromBody] AnalysisCompareRequest request,
        CancellationToken ct)
    {
        var diff = await _mutations.CompareAnalysesAsync(request.FromAnalysisId, request.ToAnalysisId, ct);
        return diff is null
            ? NotFound(ApiResponse<AnalysisDiffDto>.NotFound("One or both analyses not found."))
            : Ok(ApiResponse<AnalysisDiffDto>.Ok(diff));
    }
}
