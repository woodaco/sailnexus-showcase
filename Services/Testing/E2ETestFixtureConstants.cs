namespace SailNexus.Services.Testing;

/// <summary>
/// Stable identifiers that BDD step files reference by literal value.
/// Centralized here so the seeder, the controller, and step files all
/// agree on the canonical strings. Mirrors the constants previously
/// declared on <c>E2ETestServerFixture</c>.
/// </summary>
public static class E2ETestFixtureConstants
{
    // Identity user IDs — must match what step files hard-code.
    public const string StandardUserId = "e2e-standard-user-id";
    public const string AdminUserId = "e2e-admin-user-id";
    public const string ProUserId = "e2e-pro-user-id";
    public const string BasicUserId = "e2e-basic-user-id";
    public const string DisabledUserId = "e2e-disabled-user-id";
    public const string UnverifiedUserId = "e2e-unverified-user-id";

    // Identity emails.
    public const string StandardUserEmail = "e2e-user@test.com";
    public const string AdminUserEmail = "e2e-admin@test.com";
    public const string ProUserEmail = "e2e-pro@test.com";
    public const string BasicUserEmail = "e2e-basic@test.com";
    public const string DisabledUserEmail = "e2e-disabled@test.com";
    public const string UnverifiedUserEmail = "e2e-unverified@test.com";

    // Shared password used for every seeded e2e user. Test-only — never
    // reused in any other environment. The seed gate
    // (`TestFixtures:Enabled` + `Testing` env) keeps this off prod.
    public const string DefaultPassword = "TestPassword123!";
}
