using SailNexus.DTOs.Clusters;

namespace SailNexus.Services.Semantic.Sub;

/// <summary>
/// Read-only cluster admin surface. Powers /api/admin/clusters and
/// the /admin/clusters frontend. Mutations live on a separate interface
/// so the read path can be DI'd independently for tests.
/// </summary>
public interface IClusterAdminService
{
    Task<ClusterOverviewDto> GetOverviewAsync(CancellationToken ct = default);

    Task<PagedClusterResult<ClusterSummaryDto>> ListClustersAsync(
        ClusterListQuery query, CancellationToken ct = default);

    Task<ClusterDetailDto?> GetClusterByKeyAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default);

    Task<PagedClusterResult<ClusterMemberDto>> GetMembersAsync(
        string clusterKey, MemberListQuery query, int? analysisResultId = null,
        CancellationToken ct = default);

    Task<ClusterQualityDto?> GetQualityAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default);

    Task<ClusterLineageDto?> GetLineageAsync(
        string clusterKey, CancellationToken ct = default);

    Task<ClusterInsightsDto?> GetInsightsAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default);

    Task<ClusterHealthDto> GetHealthAsync(CancellationToken ct = default);

    Task<PagedClusterResult<AnalysisSummaryDto>> ListAnalysesAsync(
        int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// Generate 3 LLM-backed label suggestions for a cluster by sending its
    /// representative members to the Python /clusters/suggest-label
    /// endpoint. Returns null when Python is unavailable.
    /// </summary>
    Task<SailNexus.Services.Python.ClusterLabelSuggestionsDto?> SuggestLabelAsync(
        string clusterKey, int? analysisResultId = null, CancellationToken ct = default);
}
