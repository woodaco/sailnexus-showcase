namespace SailNexus.DTOs.Clusters;

// All DTOs for the cluster admin API. Grouped in one file because they form
// one tightly-coupled contract — the frontend store consumes the whole set
// as a single typed surface. Records are public sealed for trivial JSON
// round-trip + immutability.

public sealed record ClusterOverviewDto(
    int? ActiveAnalysisId,
    string? ActiveAnalysisAlgorithm,
    DateTime? ActiveAnalysisCreatedAt,
    int ClusterCount,
    int ItemCount,
    int OutlierClusterCount,
    decimal? AverageSilhouette,
    decimal? AverageCoherence,
    decimal EmbeddingCoveragePercent,
    int QdrantSqlDriftCount,
    IReadOnlyList<AnalysisSummaryDto> RecentAnalyses);

public sealed record AnalysisSummaryDto(
    int Id,
    string AnalysisId,
    string? Algorithm,
    DateTime CreatedAt,
    bool IsActive,
    int ClusterCount,
    int ItemCount,
    decimal? AverageSilhouette,
    decimal? AverageCoherence,
    string? TriggeredByUserId);

public sealed record ClusterSummaryDto(
    string Key,
    string Label,
    int Size,
    decimal CoherenceScore,
    decimal? SilhouetteScore,
    string? AlgorithmUsed,
    decimal? CentroidPriceP50,
    string? MarketCategory,
    string? ParentKey,
    bool IsOutlier,
    int AnalysisResultId);

public sealed record ClusterDetailDto(
    ClusterSummaryDto Summary,
    string? Description,
    string? KeyThemes,
    decimal? CentroidPriceP10,
    decimal? CentroidPriceP90,
    int? LineageOriginAnalysisId,
    DateTime CreatedAt,
    IReadOnlyList<ClusterMemberDto> RepresentativeItems,
    DateTime? LastOperationAt,
    string? LastOperationKind);

public sealed record ClusterMemberDto(
    int Id,
    int? BoatListingId,
    string Title,
    string? Url,
    decimal? Price,
    int? Year,
    decimal? Length,
    string? Make,
    string? Model,
    decimal SimilarityScore,
    decimal? DistanceFromCentroid,
    decimal? PriceResidual,
    bool IsRepresentative,
    bool IsOutlier);

public sealed record ClusterQualityDto(
    string ClusterKey,
    int AnalysisResultId,
    decimal? Silhouette,
    decimal Coherence,
    IReadOnlyList<HistogramBucketDto> SilhouetteHistogram,
    IReadOnlyList<HistogramBucketDto> PriceResidualHistogram,
    IReadOnlyList<HistogramBucketDto> DistanceDistribution);

public sealed record HistogramBucketDto(double Min, double Max, int Count);

public sealed record ClusterLineageDto(
    string ClusterKey,
    IReadOnlyList<ClusterLineagePointDto> History);

public sealed record ClusterLineagePointDto(
    int AnalysisId,
    DateTime AnalysisCreatedAt,
    int Size,
    decimal Coherence,
    decimal? Silhouette,
    string? ParentKey,
    double? JaccardWithPrevious);

public sealed record ClusterInsightsDto(
    string ClusterKey,
    decimal? PriceMomentum30dPercent,
    decimal? PriceMomentum60dPercent,
    decimal? PriceMomentum90dPercent,
    IReadOnlyList<DominantFeatureDto> DominantFeatures,
    IReadOnlyList<ClusterMemberDto> TopDeals);

public sealed record DominantFeatureDto(string Feature, double Weight);

public sealed record ClusterHealthDto(
    decimal EmbeddingCoveragePercent,
    int IndexedCount,
    int StaleCount,
    int NeverIndexedCount,
    int? QdrantPointCount,
    int SqlClusterItemCount,
    int DriftCount,
    DateTime? LastReconcileAt);

public sealed record ClusterListQuery(
    int? AnalysisResultId,
    int Page,
    int PageSize,
    string Sort,
    string? Filter)
{
    public static ClusterListQuery Default => new(null, 1, 25, "size", null);
}

public sealed record MemberListQuery(
    int Page,
    int PageSize,
    string Sort)
{
    public static MemberListQuery Default => new(1, 50, "similarity");
}

public sealed record PagedClusterResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record AnalysisDiffDto(
    int FromAnalysisId,
    int ToAnalysisId,
    IReadOnlyList<ClusterSummaryDto> Born,
    IReadOnlyList<ClusterSummaryDto> Died,
    IReadOnlyList<SurvivedClusterDto> Survived);

public sealed record SurvivedClusterDto(
    string Key,
    string Label,
    int SizeBefore,
    int SizeAfter,
    int SizeDelta,
    decimal CoherenceBefore,
    decimal CoherenceAfter,
    decimal CoherenceDelta);

public sealed record AnalysisCompareRequest(int FromAnalysisId, int ToAnalysisId);
