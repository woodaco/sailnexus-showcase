using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Mutable accumulator that each <see cref="IE2EPartialSeeder"/> pushes
/// into. The orchestrator constructs one per reset, hands it to every
/// seeder in turn, then projects to the immutable
/// <see cref="E2ESeedSnapshot"/> at the end.
/// </summary>
public sealed class SnapshotBuilder
{
    public List<E2ESeededUser> Users { get; } = new();
    public List<E2ESeededBoat> Boats { get; } = new();
    public List<E2ESeededAlert> Alerts { get; } = new();
    public List<E2ESeededFavorite> Favorites { get; } = new();
    public List<E2ESeededSavedSearch> SavedSearches { get; } = new();
    public List<E2ESeededBoatView> BoatViews { get; } = new();
    public List<E2ESeededPriceHistory> PriceHistories { get; } = new();
    public List<E2ESeededScraperConfig> ScraperConfigurations { get; } = new();
    public List<E2ESeededScraperRun> ScraperRuns { get; } = new();
    public List<E2ESeededActivityLog> ScraperActivityLogs { get; } = new();

    public E2ESeedSnapshot Build(E2ESeedScenario scenario, DateTime seededAtUtc)
        => new(
            Scenario: scenario,
            SeededAtUtc: seededAtUtc,
            Users: Users.AsReadOnly(),
            Boats: Boats.AsReadOnly(),
            Alerts: Alerts.AsReadOnly(),
            Favorites: Favorites.AsReadOnly(),
            SavedSearches: SavedSearches.AsReadOnly(),
            BoatViews: BoatViews.AsReadOnly(),
            PriceHistories: PriceHistories.AsReadOnly(),
            ScraperConfigurations: ScraperConfigurations.AsReadOnly(),
            ScraperRuns: ScraperRuns.AsReadOnly(),
            ScraperActivityLogs: ScraperActivityLogs.AsReadOnly());
}
