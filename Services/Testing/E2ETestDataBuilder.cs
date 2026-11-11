namespace SailNexus.Services.Testing;

/// <summary>
/// Per-reset deterministic ID factory. Every entity created by a
/// partial seeder gets its ID through here so re-runs produce the same
/// PKs and step files can reference them by literal value
/// (e.g. <c>"e2e-standard-user-id"</c>).
///
/// IDs are assigned monotonically per kind, starting at 1, restarted
/// every reset (the orchestrator constructs one builder per call).
/// </summary>
public sealed class E2ETestDataBuilder
{
    private int _nextBoatId = 1;
    private int _nextFavoriteId = 1;
    private int _nextBoatViewId = 1;
    private int _nextSavedSearchId = 1;
    private int _nextAlertId = 1;
    private int _nextPriceHistoryId = 1;
    private int _nextScraperConfigId = 1;
    private int _nextScraperRunId = 1;
    private int _nextActivityLogId = 1;
    private int _nextUserId = 1;

    public int NextUserId() => _nextUserId++;
    public int NextBoatId() => _nextBoatId++;
    public int NextFavoriteId() => _nextFavoriteId++;
    public int NextBoatViewId() => _nextBoatViewId++;
    public int NextSavedSearchId() => _nextSavedSearchId++;
    public int NextAlertId() => _nextAlertId++;
    public int NextPriceHistoryId() => _nextPriceHistoryId++;
    public int NextScraperConfigId() => _nextScraperConfigId++;
    public int NextScraperRunId() => _nextScraperRunId++;
    public int NextActivityLogId() => _nextActivityLogId++;

    /// <summary>
    /// Frozen "now" so timestamps are deterministic across re-runs.
    /// SQL Server <c>datetime2(7)</c> rounds at 100ns; round to ms here
    /// so round-trips through DTOs don't flicker the last 4 digits.
    /// </summary>
    public DateTime UtcNow { get; } = TruncateMs(DateTime.UtcNow);

    private static DateTime TruncateMs(DateTime dt)
        => new DateTime(dt.Ticks - (dt.Ticks % TimeSpan.TicksPerMillisecond), dt.Kind);
}
