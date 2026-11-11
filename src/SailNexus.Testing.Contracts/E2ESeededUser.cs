namespace SailNexus.Testing.Contracts;

/// <summary>
/// Identity-side and application-side projection of a seeded user, in the
/// shape the test process needs to reason about (driver authentication,
/// role checks, status filters). Field set is intentionally narrow — if a
/// test reaches for a property not here, the seeder needs to be updated to
/// surface it explicitly, not the test reaching back across the HTTP
/// boundary.
/// </summary>
public sealed record E2ESeededUser(
    string Id,
    string Email,
    string DisplayName,
    string Role,
    string Plan,
    bool IsActive,
    bool EmailVerified);
