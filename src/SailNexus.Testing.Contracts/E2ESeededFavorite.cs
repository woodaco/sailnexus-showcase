namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded user favorite (user→boat link).</summary>
public sealed record E2ESeededFavorite(
    int Id,
    string UserId,
    int BoatListingId,
    DateTime CreatedAt);
