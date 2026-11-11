namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded user-boat-view (recently-viewed entry).</summary>
public sealed record E2ESeededBoatView(
    int Id,
    string UserId,
    int BoatListingId,
    DateTime ViewedAt,
    int DurationSeconds);
