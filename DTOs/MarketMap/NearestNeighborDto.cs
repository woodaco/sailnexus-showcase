namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Single nearest-neighbor for /api/marketmap/boats/{boatId}/neighbors.
/// Carries the boat summary plus its similarity score and shared cluster
/// (null if the neighbor is in a different segment, surfaced as a "cross-segment match").
/// </summary>
public sealed record NearestNeighborDto(
    int BoatListingId,
    string Title,
    string? Make,
    string? Model,
    int? Year,
    decimal? Price,
    decimal? LengthFt,
    string? ImageUrl,
    decimal SimilarityScore,
    string? SharedSegmentId,
    string? SharedSegmentLabel);
