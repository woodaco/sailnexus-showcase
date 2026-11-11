namespace SailNexus.Testing.Contracts;

/// <summary>Projection of a seeded user-saved search.</summary>
public sealed record E2ESeededSavedSearch(
    int Id,
    string UserId,
    string Name,
    string FiltersJson,
    DateTime CreatedAt);
