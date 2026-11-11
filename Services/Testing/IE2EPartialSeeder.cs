namespace SailNexus.Services.Testing;

/// <summary>
/// One step of the seed pipeline. The orchestrator resolves every
/// registered <see cref="IE2EPartialSeeder"/>, filters by what the
/// active scenario allows, sorts by <see cref="Order"/>, and runs
/// each in turn against a shared <see cref="E2ESeedContext"/>.
///
/// Order convention (lower = earlier):
///   100  E2EIdentitySeeder         (creates users + roles)
///   200  E2EBoatListingSeeder      (boats — most rows depend on these)
///   300  E2EUserActivitySeeder     (favorites, views, saved searches)
///   400  E2EAlertingSeeder         (price alerts, price history)
///   500  E2EScraperSeeder          (configs + runs + activity logs)
///   550  E2EAdaptiveLearningSeeder (learning rules, applications, events)
///   600  E2ESubscriptionSeeder     (plans + Stripe customer stubs)
///   700  E2EEnrichmentSeeder       (jobs in moderation states)
///   800  E2EPromotedFixtureSeeder  (one promoted fixture per status)
///
/// New seeders pick a band that reflects their dependency floor.
/// </summary>
public interface IE2EPartialSeeder
{
    /// <summary>Lower numbers run first.</summary>
    int Order { get; }

    /// <summary>
    /// Names of the scenarios this seeder participates in. The
    /// orchestrator skips seeders whose <c>Scenarios</c> set doesn't
    /// contain the active scenario. <see cref="SailNexus.Testing.Contracts.E2ESeedScenario.Empty"/>
    /// is implicitly excluded for every seeder.
    /// </summary>
    IReadOnlySet<SailNexus.Testing.Contracts.E2ESeedScenario> Scenarios { get; }

    /// <summary>
    /// Run the seed step. Implementations populate
    /// <paramref name="ctx"/>'s EF contexts, then push the rows they
    /// produced onto the <see cref="SnapshotBuilder"/> via
    /// <paramref name="snapshot"/> for inclusion in the response DTO.
    /// </summary>
    Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct);
}
