using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Backend-side seeder that owns ALL test data shape decisions for the
/// E2E suite. The test process is a thin client; it calls
/// <see cref="ResetAndReseedAsync"/> via
/// <c>POST /api/admin/test-fixtures/reset?scenario={scenario}</c>, gets
/// back an <see cref="E2ESeedSnapshot"/>, and reads it as needed.
///
/// Implementations MUST be idempotent across calls — every call wipes
/// the database and rebuilds it fresh. The seeder never appends to
/// existing data.
///
/// The service is registered ONLY when:
///   * <c>ASPNETCORE_ENVIRONMENT == "Testing"</c>, AND
///   * <c>TestFixtures:Enabled == true</c> in configuration.
///
/// Anything else throws at startup (defense-in-depth in
/// <c>ServiceCollectionExtensions</c>) so production never has the
/// seeder DI'd.
/// </summary>
public interface IE2ETestDataSeeder
{
    /// <summary>
    /// Reset the database (drops + recreates schemas via
    /// <c>IAdminDatabaseResetManager.ResetAllDatabasesAsync</c>) and run the
    /// scenario's allowed partial seeders in dependency order.
    /// Returns the full set of rows produced, projected into wire DTOs.
    /// </summary>
    Task<E2ESeedSnapshot> ResetAndReseedAsync(
        E2ESeedScenario scenario,
        CancellationToken ct = default);

    /// <summary>
    /// Read-only projection of the most-recently-seeded state. Useful
    /// for "what's currently there?" checks without forcing a reset.
    /// Returns <see cref="E2ESeedSnapshot.Empty"/> if nothing has been
    /// seeded yet in this process lifetime.
    /// </summary>
    Task<E2ESeedSnapshot> GetCurrentSnapshotAsync(CancellationToken ct = default);
}
