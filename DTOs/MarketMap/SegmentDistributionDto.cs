namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Histogram bucket used by SegmentDistributionCharts on the segment detail page.
/// Numeric histograms (price, year, length) use BinStart/BinEnd; categorical
/// histograms (location, hull material) use Label only.
/// </summary>
public sealed record DistributionBucketDto(
    string Label,
    decimal? BinStart,
    decimal? BinEnd,
    int Count);

public sealed record SegmentDistributionsDto(
    IReadOnlyList<DistributionBucketDto> Price,
    IReadOnlyList<DistributionBucketDto> Year,
    IReadOnlyList<DistributionBucketDto> Length,
    IReadOnlyList<DistributionBucketDto> Location);
