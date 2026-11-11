namespace SailNexus.Services.Semantic.Sub;

/// <summary>
/// Assigns stable ClusterKey + ParentClusterKey values to the clusters of a
/// newly-completed analysis. Inherits keys from the previously-active analysis
/// when the new cluster's member set overlaps an old one by Jaccard ≥ 0.4.
/// Must be invoked AFTER cluster + item rows are persisted and BEFORE the
/// active-analysis pointer flips, so it can read the still-current "previous"
/// analysis as the reference.
/// </summary>
public interface IClusterLineageAssigner
{
    Task AssignLineageAsync(int newAnalysisResultId, CancellationToken cancellationToken = default);
}
