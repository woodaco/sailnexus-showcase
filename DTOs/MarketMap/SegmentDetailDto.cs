namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Full segment payload for /api/marketmap/segments/{id}. Carries summary,
/// distribution buckets, representative boats, top outliers, and the
/// geo-points needed by the Leaflet mini-map on the segment detail view.
/// </summary>
public sealed record SegmentDetailDto(
    MarketSegmentSummaryDto Summary,
    SegmentDistributionsDto Distributions,
    IReadOnlyList<SegmentBoatDto> Representatives,
    IReadOnlyList<SegmentBoatDto> Outliers,
    int TotalBoats);
