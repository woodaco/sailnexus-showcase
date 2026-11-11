namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Single (x=length, y=price) point on the headline scatter chart. The
/// frontend renders up to ~5000 of these without re-fetching cluster detail.
/// </summary>
public sealed record MarketSegmentSamplePointDto(
    int BoatId,
    decimal? Price,
    decimal? LengthFt,
    int? Year,
    string? Make,
    string? Model,
    string? ImageUrl,
    decimal SimilarityScore);
