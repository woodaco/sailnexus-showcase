namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration block (<c>TestFixtures</c>) that gates the E2E
/// test-fixtures controller + seeder. Default-off in every appsettings
/// file shipped to production. Enabled only via Testing-environment
/// overrides (env var or appsettings.Testing.json).
///
/// Defense-in-depth: <see cref="Enabled"/> alone is not sufficient to
/// activate the seeder. The DI registration ALSO checks
/// <c>IHostEnvironment.IsEnvironment("Testing")</c>, AND the controller
/// rejects requests when either gate is false. Three independent
/// layers — production has to fail three different checks for the
/// reset endpoint to ever respond.
/// </summary>
public sealed class TestFixturesOptions
{
    /// <summary>
    /// Master enable. False in production by default. Setting this to
    /// true under <c>ASPNETCORE_ENVIRONMENT=Production</c> causes a
    /// FATAL startup error — see
    /// <c>ServiceCollectionExtensions.AddE2ETestFixtures</c>.
    /// </summary>
    public bool Enabled { get; set; } = false;
}
