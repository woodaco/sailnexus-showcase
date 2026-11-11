using SailNexus.DTOs.Clusters;

namespace SailNexus.Services.Semantic.Sub;

/// <summary>
/// Cluster admin mutations. Kept separate from
/// <see cref="IClusterAdminService"/> so the read path stays trivially
/// mockable in tests. Every operation writes a
/// <c>ClusterOperationAudit</c> row.
/// </summary>
public interface IClusterMutationService
{
    Task<ClusterDetailDto?> RelabelAsync(
        string clusterKey,
        RelabelRequest request,
        string actorUserId,
        int? analysisResultId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Promote a non-active clustering analysis to active. Demotes whatever
    /// was previously active. Writes a ClusterOperationAudit row tagged
    /// 'activate'.
    /// </summary>
    Task<bool> ActivateAnalysisAsync(int analysisResultId, string actorUserId, CancellationToken ct = default);

    /// <summary>
    /// Hard-delete a non-active clustering analysis and its clusters + items.
    /// Returns false if the analysis is currently active (must activate
    /// something else first) or doesn't exist.
    /// </summary>
    Task<bool> DiscardAnalysisAsync(int analysisResultId, string actorUserId, CancellationToken ct = default);

    /// <summary>
    /// Compute the born / died / survived diff between two analyses by
    /// ClusterKey. Survived clusters report size + coherence deltas.
    /// </summary>
    Task<AnalysisDiffDto?> CompareAnalysesAsync(int fromAnalysisId, int toAnalysisId, CancellationToken ct = default);

    /// <summary>
    /// Merge the source cluster into the target. Reassigns every item from
    /// source → target, recomputes target.Size, deletes source. Same-analysis
    /// only; cross-analysis merge is rejected.
    /// </summary>
    Task<ClusterDetailDto?> MergeAsync(
        string sourceKey, string targetKey, string actorUserId,
        int? analysisResultId = null, CancellationToken ct = default);

    /// <summary>
    /// Move a set of cluster items from one cluster to another within the
    /// same analysis. Recomputes both clusters' Size.
    /// </summary>
    Task<MoveItemsResult?> MoveItemsAsync(
        string sourceKey, MoveItemsRequest request, string actorUserId,
        int? analysisResultId = null, CancellationToken ct = default);

    /// <summary>
    /// Toggle the per-item outlier flag. Outliers are excluded from
    /// coherence aggregates + drop the cluster's coherence/silhouette
    /// view.
    /// </summary>
    Task<bool> MarkItemOutlierAsync(
        string clusterKey, int itemId, bool isOutlier, string actorUserId,
        int? analysisResultId = null, CancellationToken ct = default);

    /// <summary>
    /// Split a cluster into K sub-clusters via the Python
    /// /clusters/split endpoint. Creates K new SemanticCluster rows,
    /// reassigns items by Python's label output, deletes the source.
    /// Returns the new cluster keys (lineage-inherited from the source).
    /// </summary>
    Task<SplitResult?> SplitAsync(
        string clusterKey, SplitRequest request, string actorUserId,
        int? analysisResultId = null, CancellationToken ct = default);

    /// <summary>
    /// Recompute the cluster centroid from its members and upsert to
    /// Qdrant. Sql-side just writes the audit row; the Qdrant write is
    /// the only state change.
    /// </summary>
    Task<ResyncResult?> RecomputeCentroidAsync(
        string clusterKey, string actorUserId,
        int? analysisResultId = null, CancellationToken ct = default);
}

public sealed record RelabelRequest(string Label, string? Description, string? KeyThemes);
public sealed record MoveItemsRequest(IReadOnlyList<int> ItemIds, string TargetClusterKey);
public sealed record MoveItemsResult(string SourceKey, string TargetKey, int MovedCount, int SourceSizeAfter, int TargetSizeAfter);
public sealed record SplitRequest(string Algorithm, int K, int RandomSeed = 42);
public sealed record SplitResult(string SourceKey, IReadOnlyList<string> NewClusterKeys, int TotalItemsMoved);
public sealed record ResyncResult(string ClusterKey, bool CentroidUpserted, int MembersIndexed, int MembersFailed, int CentroidDimension);
