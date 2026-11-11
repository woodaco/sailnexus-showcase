namespace SailNexus.Services.Scrapers;

/// <summary>
/// Global gate for scraper execution. Every code path that triggers a scrape
/// (manual run-now, scheduled jobs, watched-boat rescrape, enrichment, etc.)
/// acquires a lease before forwarding to the Python scraper service.
///
/// Two limits are enforced:
/// <list type="bullet">
///   <item><description>Max concurrent leases (semaphore) — from <c>SystemSettings.MaxConcurrentScrapers</c>.</description></item>
///   <item><description>Min interval between grants (rate limit) — from <c>SystemSettings.MinDelayBetweenScrapersSeconds</c>.</description></item>
/// </list>
///
/// The gate subscribes to <see cref="SailNexus.Services.Configuration.ISystemSettingsLiveStore"/>
/// and reconfigures itself live whenever an admin saves new settings.
///
/// Single source of truth: replaces the previous DB-counted check in
/// <c>ScheduledJobPollerJob</c> AND the dedicated single-worker enrichment
/// Hangfire server. Both used to be parallel mechanisms with different gaps.
/// </summary>
public interface IScraperConcurrencyGate
{
    /// <summary>
    /// Acquire a scraper slot. Blocks until a permit is available AND the
    /// minimum-interval rate limit has elapsed. Returns a lease whose
    /// <c>Dispose</c> releases the slot.
    /// </summary>
    /// <param name="callerTag">Free-form identifier for logging — e.g.
    /// <c>"manual:run-scraper-7"</c>, <c>"job:WatchedBoatRescrape:42"</c>,
    /// <c>"enrich:listing-1234"</c>. Logged on acquire and release.</param>
    /// <param name="cancellationToken">Cancels the wait, not the work.</param>
    Task<IDisposable> AcquireAsync(string callerTag, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically reconfigure the gate. Growing the cap releases new permits
    /// immediately. Shrinking the cap drains naturally — in-flight leases
    /// run to completion, and the next N releases are swallowed instead of
    /// returning to the semaphore.
    /// </summary>
    void Reconfigure(int maxConcurrent, int minIntervalSeconds);

    /// <summary>Current target maximum concurrent scrapers.</summary>
    int MaxPermits { get; }

    /// <summary>How many permits are currently free for new acquires.</summary>
    int AvailablePermits { get; }

    /// <summary>How many leases are currently in use.</summary>
    int InUseCount { get; }
}
