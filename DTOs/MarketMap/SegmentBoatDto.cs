namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Single boat within a segment, enriched with cluster-relative fields
/// (similarity to centroid, price residual) so the UI can sort/highlight
/// outliers without a separate query.
/// </summary>
public sealed record SegmentBoatDto(
    int BoatListingId,
    string Title,
    string? Make,
    string? Model,
    int? Year,
    decimal? Price,
    decimal? LengthFt,
    string? City,
    string? State,
    decimal? Latitude,
    decimal? Longitude,
    string? ImageUrl,
    string? SourceUrl,
    decimal SimilarityScore,
    decimal? PriceResidual,
    bool IsRepresentative);
