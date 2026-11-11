using Microsoft.AspNetCore.Identity;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Per-reset working state passed to every <see cref="IE2EPartialSeeder"/>.
/// Owns the EF contexts, the Identity managers, the deterministic ID
/// builder, and the cross-seeder carry-bag (e.g. user IDs created by
/// <see cref="E2EIdentitySeeder"/> that downstream seeders need to
/// reference). The orchestrator constructs one fresh per call.
/// </summary>
public sealed class E2ESeedContext
{
    public required SailboatNexusContext Db { get; init; }
    public required IdentityContext IdentityDb { get; init; }
    public required UserManager<ApplicationUser> UserManager { get; init; }
    public required RoleManager<IdentityRole> RoleManager { get; init; }
    public required E2ESeedScenario Scenario { get; init; }
    public required E2ETestDataBuilder Builder { get; init; }

    /// <summary>
    /// Cross-seeder carry. Earlier seeders (e.g. identity) drop entries
    /// like <c>("standardUserId", "e2e-standard-user-id")</c>; later
    /// seeders (favorites, alerts) read them. Avoids re-querying the DB
    /// for IDs that were just inserted.
    /// </summary>
    public Dictionary<string, object> Carry { get; } = new();

    public T GetCarry<T>(string key)
        => (T)Carry[key];

    public bool TryGetCarry<T>(string key, out T value)
    {
        if (Carry.TryGetValue(key, out var raw) && raw is T t)
        {
            value = t;
            return true;
        }
        value = default!;
        return false;
    }
}
