namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a single price-history snapshot for a boat.</summary>
public sealed record E2ESeededPriceHistory(
    int Id,
    int BoatListingId,
    decimal Price,
    string Currency,
    DateTime RecordedDate);
