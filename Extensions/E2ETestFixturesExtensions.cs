using Microsoft.Extensions.Hosting;
using SailNexus.Models.Configuration;
using SailNexus.Services.Testing;

namespace SailNexus.Extensions;

/// <summary>
/// DI registration for the E2E test-fixtures stack (seeder + partial
/// seeders). Kept in its own file (not the monolithic
/// <c>ServiceCollectionExtensions</c>) so the gating logic + the fatal
/// guard are easy to audit independently.
/// </summary>
public static class E2ETestFixturesExtensions
{
    /// <summary>
    /// Environment names where the test-fixtures controller is allowed
    /// to register. <c>Testing</c> is the in-process unit/integration
    /// test mode (every external service is mocked by
    /// <c>TestWebApplicationFactory</c>). <c>E2E</c> is the
    /// real-services-on-Docker mode used by the BDD/Playwright suite —
    /// in that mode the backend talks to a real SQL Server / Redis /
    /// Qdrant / Python-scraper container, but the test-fixtures
    /// endpoint is still required so the suite can reset+seed via HTTP.
    ///
    /// Both env names are accepted; <c>Production</c> / <c>Development</c>
    /// / <c>Staging</c> never see the seeder.
    /// </summary>
    private static readonly string[] AllowedEnvironments = ["Testing", "E2E"];

    /// <summary>
    /// Conditionally register <see cref="IE2ETestDataSeeder"/> + every
    /// partial seeder. The registration only fires when:
    ///   * <c>ASPNETCORE_ENVIRONMENT</c> is one of
    ///     <see cref="AllowedEnvironments"/>, AND
    ///   * <c>TestFixtures:Enabled == true</c>.
    ///
    /// FATAL guard: if <c>TestFixtures:Enabled = true</c> is set under
    /// <c>ASPNETCORE_ENVIRONMENT == "Production"</c>, this method
    /// throws at startup. The reasoning is recorded inline so the
    /// next operator can't "fix" the guard by silencing it — they have
    /// to remove <c>TestFixtures:Enabled</c> from the misconfigured
    /// appsettings instead.
    /// </summary>
    public static IServiceCollection AddE2ETestFixtures(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment env)
    {
        var enabled = configuration.GetValue<bool>("TestFixtures:Enabled", false);

        if (env.IsProduction() && enabled)
        {
            throw new InvalidOperationException(
                "TestFixtures:Enabled=true is FATAL in Production. " +
                "The seeder + reset endpoint exposes a destructive HTTP " +
                "surface that wipes the database. Remove the flag from " +
                "this deployment's appsettings; do NOT 'fix' by editing " +
                "this guard. If you genuinely need to seed test data in " +
                "a production-like environment, switch ASPNETCORE_ENVIRONMENT " +
                "to Testing or E2E first.");
        }

        var envAllowed = AllowedEnvironments.Any(env.IsEnvironment);
        if (!envAllowed || !enabled)
        {
            // Production / Development / Staging path — neither the
            // seeder nor any partial seeder is registered. Controllers
            // referencing IE2ETestDataSeeder via DI will throw at
            // resolution time, which is the desired behavior (the
            // controller's gate also returns 403 before it ever
            // resolves the dependency).
            return services;
        }

        services.Configure<TestFixturesOptions>(configuration.GetSection("TestFixtures"));

        services.AddScoped<IE2ETestDataSeeder, E2ETestDataSeeder>();

        // Order convention is documented on IE2EPartialSeeder.
        services.AddScoped<IE2EPartialSeeder, E2EIdentitySeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EBoatListingSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EClusterSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EUserActivitySeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EAlertingSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EScraperSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EAdaptiveLearningSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2ESubscriptionSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EEnrichmentSeeder>();
        services.AddScoped<IE2EPartialSeeder, E2EPromotedFixtureSeeder>();

        // E2E mode + ManagedLlm enabled: pre-seed the managed-LLM
        // topology at backend boot so every scenario has a healthy
        // text-gen + embedding instance available from the very first
        // request. The LLM infra tables are excluded from the per-
        // scenario truncate so the bootstrap is a one-shot boot cost.
        var managedLlmEnabled = configuration.GetValue<bool>("ManagedLlm:Enabled", false);
        if (env.IsEnvironment("E2E") && managedLlmEnabled)
        {
            services.AddHostedService<E2ELlmBootstrapHostedService>();
        }

        return services;
    }
}
