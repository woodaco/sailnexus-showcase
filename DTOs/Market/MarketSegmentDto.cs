namespace SailNexus.DTOs.Market;

/// <summary>
/// Lightweight market-segment row shown in the MarketWatch picker on the
/// alerts page. Derived from the latest <c>MarketTrend</c> row per segment so
/// users can browse real segments and see how active they are.
/// </summary>
public sealed record MarketSegmentDto(
    string SegmentKey,
    string Make,
    string Model,
    string? LengthRange,
    string? Region,
    int ActiveListingCount,
    DateTime LatestTrendDate);
