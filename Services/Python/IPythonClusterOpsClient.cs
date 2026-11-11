namespace SailNexus.Services.Python;

/// <summary>
/// .NET-side typed client for the Python cluster admin sub-router
/// (scraper_service/api/semantic/cluster_admin_api.py). Wraps the four
/// endpoints that power the deferred cluster mutations: suggest-label,
/// quality, split, resync-centroid.
/// </summary>
public interface IPythonClusterOpsClient
{
    Task<ClusterLabelSuggestionsDto?> SuggestLabelAsync(
        string clusterKey,
        string? algorithm,
        string? marketCategory,
        string? currentLabel,
        IReadOnlyList<ClusterMemberPayload> representativeItems,
        CancellationToken ct = default);

    Task<ClusterQualityFromPythonDto?> ComputeQualityAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        IReadOnlyList<ClusterMemberPayload>? otherMembers,
        CancellationToken ct = default);

    Task<ClusterSplitResultDto?> SplitAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        string algorithm,
        int k,
        int randomSeed,
        CancellationToken ct = default);

    Task<ResyncCentroidResultDto?> ResyncCentroidAsync(
        string clusterKey,
        IReadOnlyList<ClusterMemberPayload> members,
        string collection,
        CancellationToken ct = default);
}

public sealed record ClusterMemberPayload(
    string ItemId,
    string? Title,
    string? Make,
    string? Model,
    int? Year,
    decimal? Price,
    decimal? Length,
    string? Description);

public sealed record ClusterLabelSuggestionDto(
    string Label,
    string Description,
    IReadOnlyList<string> KeyThemes,
    double Confidence);

public sealed record ClusterLabelSuggestionsDto(
    string ClusterKey,
    IReadOnlyList<ClusterLabelSuggestionDto> Suggestions);

public sealed record ClusterQualityItemDto(
    string ItemId,
    double Silhouette,
    double DistanceFromCentroid);

public sealed record ClusterQualityFromPythonDto(
    string ClusterKey,
    int MemberCount,
    double? MeanSilhouette,
    IReadOnlyList<ClusterQualityItemDto> Items);

public sealed record ClusterSplitAssignmentDto(
    int SubIndex,
    string ItemId,
    double SimilarityToCentroid);

public sealed record ClusterSplitCentroidSummaryDto(
    int SubIndex,
    int Size,
    double? MedianPrice,
    double? MedianLength,
    int? MedianYear,
    IReadOnlyList<string> SampleTitles);

public sealed record ClusterSplitResultDto(
    string ClusterKey,
    string AlgorithmUsed,
    int K,
    IReadOnlyList<ClusterSplitAssignmentDto> Assignments,
    IReadOnlyList<ClusterSplitCentroidSummaryDto> CentroidSummaries);

public sealed record ResyncCentroidResultDto(
    string ClusterKey,
    bool CentroidUpserted,
    int MembersIndexed,
    int MembersFailed,
    int CentroidDimension);
