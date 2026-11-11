namespace SailNexus.Services.Analytics;

/// <summary>
/// Surgical eviction of analytics cache entries on write events. Every write
/// manager that mutates state visible to analytics (listings, favorites,
/// alerts, deal scores, daily/trend aggregates) MUST call the appropriate
/// method here at the end of the write transaction so downstream readers
/// see the change before the natural TTL (<see cref="AnalyticsCachePolicy"/>) expires.
/// </summary>
public interface IAnalyticsCacheInvalidator
{
    /// <summary>
    /// Evict every cache entry scoped to a specific listing (price prediction,
    /// quality assessment, per-listing analytics). Also evicts market-wide
    /// aggregate caches when the listing change meaningfully perturbs them
    /// (new/delete/price-change beyond 5%).
    /// </summary>
    Task InvalidateListingScopedAsync(int listingId, bool marketAggregatesAlsoChanged, CancellationToken cancellationToken = default);

    /// <summary>
    /// Evict every cache entry scoped to a specific user (KPIs, watchlist
    /// movers, summary). Called after favorite add/remove, alert changes,
    /// saved-search create/delete.
    /// </summary>
    Task InvalidateUserScopedAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Evict every cache entry scoped to a segment key. Called after
    /// saved-search edits.
    /// </summary>
    Task InvalidateSegmentScopedAsync(string segmentKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Evict every market-wide aggregate cache (insights, statistics,
    /// trends, dashboard, sentiment). Called at the end of
    /// DailyMetricsBackgroundJob and MarketTrendAggregationJob.
    /// </summary>
    Task InvalidateMarketWideAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Evict every admin cache (overview, system metrics, scraper metrics).
    /// Called after scraper run completion and admin-visible state changes.
    /// </summary>
    Task InvalidateAdminAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Evict every data-quality cache (assessments, reports, trends).
    /// Called after DataQualityAssessments writes.
    /// </summary>
    Task InvalidateQualityAsync(CancellationToken cancellationToken = default);
}
