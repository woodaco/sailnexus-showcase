namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded price-alert subscription.</summary>
public sealed record E2ESeededAlert(
    int Id,
    string UserId,
    int? BoatListingId,
    string AlertType,
    decimal? Threshold,
    string Channel,
    bool IsEnabled);
