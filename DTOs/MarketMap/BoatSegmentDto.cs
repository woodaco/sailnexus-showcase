namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Result of /api/marketmap/boats/{boatId}/segment. Tells the frontend which
/// cluster a boat belongs to in the active analysis so the boat detail page
/// can render the "Segment: ..." strip and route to /app/market-map?segment=...
/// </summary>
public sealed record BoatSegmentDto(
    int BoatListingId,
    string SegmentId,
    string SegmentLabel,
    string? MarketCategory,
    int SegmentSize,
    decimal SimilarityScore,
    decimal? PriceResidual);
