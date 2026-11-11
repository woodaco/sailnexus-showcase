namespace SailNexus.Testing.Contracts;

/// <summary>
/// Result of <c>POST /api/admin/test-fixtures/reset?scenario={scenario}</c>:
/// the full set of rows the seeder produced, projected into wire-friendly
/// records. Test scenarios bind to this object via the BDD scenario
/// context (<c>sc["Snapshot"]</c>) and read whatever they need by index
/// or by predicate.
///
/// All collections are non-null. Empty collections mean "this scenario
/// did not produce rows of that kind" — never null.
/// </summary>
public sealed record E2ESeedSnapshot(
    E2ESeedScenario Scenario,
    DateTime SeededAtUtc,
    IReadOnlyList<E2ESeededUser> Users,
    IReadOnlyList<E2ESeededBoat> Boats,
    IReadOnlyList<E2ESeededAlert> Alerts,
    IReadOnlyList<E2ESeededFavorite> Favorites,
    IReadOnlyList<E2ESeededSavedSearch> SavedSearches,
    IReadOnlyList<E2ESeededBoatView> BoatViews,
    IReadOnlyList<E2ESeededPriceHistory> PriceHistories,
    IReadOnlyList<E2ESeededScraperConfig> ScraperConfigurations,
    IReadOnlyList<E2ESeededScraperRun> ScraperRuns,
    IReadOnlyList<E2ESeededActivityLog> ScraperActivityLogs)
{
    /// <summary>Canonical empty snapshot — used as a placeholder before the
    /// first reset call lands, never as a real test seed.</summary>
    public static E2ESeedSnapshot Empty { get; } = new(
        Scenario: E2ESeedScenario.Empty,
        SeededAtUtc: DateTime.MinValue,
        Users: Array.Empty<E2ESeededUser>(),
        Boats: Array.Empty<E2ESeededBoat>(),
        Alerts: Array.Empty<E2ESeededAlert>(),
        Favorites: Array.Empty<E2ESeededFavorite>(),
        SavedSearches: Array.Empty<E2ESeededSavedSearch>(),
        BoatViews: Array.Empty<E2ESeededBoatView>(),
        PriceHistories: Array.Empty<E2ESeededPriceHistory>(),
        ScraperConfigurations: Array.Empty<E2ESeededScraperConfig>(),
        ScraperRuns: Array.Empty<E2ESeededScraperRun>(),
        ScraperActivityLogs: Array.Empty<E2ESeededActivityLog>());
}
