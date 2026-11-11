using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Services.Scrapers;

/// <inheritdoc />
public sealed class ScraperConcurrencyGate : IScraperConcurrencyGate, IDisposable
{
    // Hard ceiling on the semaphore's initial allocation. Reconfigure cannot
    // grow MaxPermits past this without recreating the semaphore. Set well
    // above any sane production value.
    private const int SemaphoreCeiling = 1024;

    private readonly ILogger<ScraperConcurrencyGate> _logger;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly SemaphoreSlim _semaphore;
    private readonly object _gateLock = new();

    private int _maxPermits;
    private int _semaphoreAllocated;     // Total permits the semaphore was started with (always SemaphoreCeiling)
    private int _semaphoreInUse;         // How many of the allocated permits we've handed out (active leases)
    private int _swallowOnRelease;       // Pending shrink debit — releases that should be swallowed instead of returned to the semaphore
    private int _minIntervalSeconds;
    private DateTime _nextGrantUtc = DateTime.MinValue;

    public ScraperConcurrencyGate(
        ILogger<ScraperConcurrencyGate> logger,
        ISystemSettingsLiveStore liveStore)
    {
        _logger = logger;
        _liveStore = liveStore;

        // Start with the live store's current snapshot. The store is
        // hydrated by SystemSettingsLiveStoreInitializer before any scraper
        // request can land; if for some reason it hasn't been hydrated yet,
        // Current returns a default SystemSettings with sane model defaults.
        var initial = liveStore.Current;

        // Allocate the semaphore at the ceiling. We control how many permits
        // are *effectively* available via _maxPermits and the swallow-on-release
        // bookkeeping below. This lets Reconfigure resize without ever creating
        // a new semaphore (which would lose any in-flight waiters).
        _semaphore = new SemaphoreSlim(0, SemaphoreCeiling);
        _semaphoreAllocated = 0;

        ApplyConfiguration(initial.MaxConcurrentScrapers, initial.MinDelayBetweenScrapersSeconds);

        liveStore.Changed += OnSettingsChanged;
    }

    private void OnSettingsChanged(SystemSettings settings)
    {
        Reconfigure(settings.MaxConcurrentScrapers, settings.MinDelayBetweenScrapersSeconds);
    }

    public int MaxPermits => Volatile.Read(ref _maxPermits);

    public int AvailablePermits
    {
        get
        {
            var max = Volatile.Read(ref _maxPermits);
            var inUse = Volatile.Read(ref _semaphoreInUse);
            var available = max - inUse;
            return available > 0 ? available : 0;
        }
    }

    public int InUseCount => Volatile.Read(ref _semaphoreInUse);

    public void Reconfigure(int maxConcurrent, int minIntervalSeconds)
    {
        if (maxConcurrent < 1) maxConcurrent = 1;
        if (maxConcurrent > SemaphoreCeiling) maxConcurrent = SemaphoreCeiling;
        if (minIntervalSeconds < 0) minIntervalSeconds = 0;

        ApplyConfiguration(maxConcurrent, minIntervalSeconds);
    }

    private void ApplyConfiguration(int maxConcurrent, int minIntervalSeconds)
    {
        lock (_gateLock)
        {
            var oldMax = _maxPermits;
            var oldMinInterval = _minIntervalSeconds;

            _maxPermits = maxConcurrent;
            _minIntervalSeconds = minIntervalSeconds;

            // Make the semaphore reflect the new effective ceiling.
            // Target permits = maxConcurrent. We currently have _semaphoreAllocated
            // permits issued by the semaphore (some in use, some free). If we
            // need MORE, Release the difference. If we need FEWER, try to
            // immediately reclaim any free permits from the semaphore (so that
            // new acquires after this Reconfigure cannot exceed the new cap),
            // and debit any remaining excess so lease disposals swallow it.
            var delta = maxConcurrent - _semaphoreAllocated;
            if (delta > 0)
            {
                _semaphore.Release(delta);
                _semaphoreAllocated += delta;
            }
            else if (delta < 0)
            {
                var toShrink = -delta;
                // Drain any currently-free permits without blocking. Each
                // successful Wait(0) absorbs one free permit and reduces the
                // shrink amount by one.
                while (toShrink > 0 && _semaphore.Wait(0))
                {
                    toShrink--;
                    _semaphoreAllocated--;
                }
                // Whatever shrink amount remains will be absorbed when the
                // currently in-use leases get released.
                if (toShrink > 0)
                {
                    _swallowOnRelease += toShrink;
                    _semaphoreAllocated -= toShrink;
                }
            }

            if (oldMax != maxConcurrent || oldMinInterval != minIntervalSeconds)
            {
                _logger.LogInformation(
                    "ScraperConcurrencyGate reconfigured: MaxConcurrent {OldMax} -> {NewMax}, MinIntervalSeconds {OldInterval} -> {NewInterval}",
                    oldMax, maxConcurrent, oldMinInterval, minIntervalSeconds);
            }
        }
    }

    public async Task<IDisposable> AcquireAsync(string callerTag, CancellationToken cancellationToken = default)
    {
        // Step 1: Block on the concurrency cap.
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

        // Step 2: Enforce the minimum-interval rate limit (between grants, not
        // between releases). Compute the wait inside the lock, then release
        // the lock and Task.Delay outside it so we don't hold _gateLock during
        // the actual wait.
        TimeSpan wait;
        lock (_gateLock)
        {
            var now = DateTime.UtcNow;
            wait = _nextGrantUtc - now;
            if (wait < TimeSpan.Zero) wait = TimeSpan.Zero;

            var grantTime = wait > TimeSpan.Zero ? now + wait : now;
            _nextGrantUtc = grantTime + TimeSpan.FromSeconds(_minIntervalSeconds);

            Interlocked.Increment(ref _semaphoreInUse);
        }

        if (wait > TimeSpan.Zero)
        {
            try
            {
                await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Caller cancelled while we were rate-limit-waiting. Roll back
                // the in-use count and the semaphore permit so we don't leak.
                Interlocked.Decrement(ref _semaphoreInUse);
                ReleaseSemaphorePermit();
                throw;
            }
        }

        var inUse = Volatile.Read(ref _semaphoreInUse);
        var max = Volatile.Read(ref _maxPermits);
        _logger.LogInformation(
            "ScraperConcurrencyGate acquired ({InUse}/{Max}) by {Tag}",
            inUse, max, callerTag);

        return new Lease(this, callerTag);
    }

    private void ReleaseLease(string callerTag)
    {
        var remaining = Interlocked.Decrement(ref _semaphoreInUse);
        ReleaseSemaphorePermit();

        var max = Volatile.Read(ref _maxPermits);
        _logger.LogInformation(
            "ScraperConcurrencyGate released ({InUse}/{Max}) by {Tag}",
            remaining, max, callerTag);
    }

    /// <summary>
    /// Returns one permit to the semaphore, OR — if a shrink debit is pending —
    /// swallows it instead. Called from <see cref="ReleaseLease"/> and from the
    /// cancellation rollback path inside <see cref="AcquireAsync"/>.
    /// </summary>
    private void ReleaseSemaphorePermit()
    {
        lock (_gateLock)
        {
            if (_swallowOnRelease > 0)
            {
                _swallowOnRelease--;
            // Permit is swallowed: it does NOT go back to the semaphore.
            // _semaphoreAllocated was already decremented in ApplyConfiguration.
            }
            else
            {
                _semaphore.Release();
            }
        }
    }

    public void Dispose()
    {
        _liveStore.Changed -= OnSettingsChanged;
        _semaphore.Dispose();
    }

    private sealed class Lease : IDisposable
    {
        private readonly ScraperConcurrencyGate _gate;
        private readonly string _callerTag;
        private int _disposed;

        public Lease(ScraperConcurrencyGate gate, string callerTag)
        {
            _gate = gate;
            _callerTag = callerTag;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _gate.ReleaseLease(_callerTag);
            }
        }
    }
}
