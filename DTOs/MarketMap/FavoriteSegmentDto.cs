namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// "You're shopping in N segments" row for the Your Match rail. One row per
/// distinct segment that contains at least one of the user's favorites.
/// </summary>
public sealed record FavoriteSegmentDto(
    string SegmentId,
    string SegmentLabel,
    string? MarketCategory,
    int FavoriteCount,
    int TotalBoatsInSegment,
    decimal? CentroidPriceP50);
