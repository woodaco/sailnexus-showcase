namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Card-level cluster summary for the Market Map overview view and segment chips.
/// One row per cluster of the currently-active analysis. Includes a bounded
/// sample of points so the headline scatter renders without N+1 calls.
/// </summary>
public sealed record MarketSegmentSummaryDto(
    string Id,
    string Label,
    string? Description,
    int BoatCount,
    decimal CoherenceScore,
    decimal? SilhouetteScore,
    string AlgorithmUsed,
    decimal? CentroidPriceP10,
    decimal? CentroidPriceP50,
    decimal? CentroidPriceP90,
    decimal? AverageLength,
    string? MarketCategory,
    IReadOnlyList<string> KeyThemes,
    IReadOnlyList<MarketSegmentSamplePointDto> SamplePoints,
    DateTime LastComputedAt);
