using System.Text.Json;
using StackExchange.Redis;

namespace SailNexus.Services.Idempotency;

/// <summary>
/// Redis-backed idempotency using SET NX EX for first-caller election and
/// a "result:" companion key for cached payloads. Designed for cross-process
/// dedup (admin double-clicks across two browser tabs, Python webhook retries
/// across pod restarts).
/// </summary>
public sealed class RedisIdempotencyService : IIdempotencyService
{
    private const string LockKeyPrefix = "idempotency:lock:";
    private const string ResultKeyPrefix = "idempotency:result:";

    // Backoff for callers that find the lock held and wait for the first
    // caller's result. Keeps Redis load bounded under burst contention.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    // Cap on how long a contending caller will wait for the first caller's
    // result before giving up. Should be at least as long as the longest
    // work() execution we expect on the keyed action.
    private static readonly TimeSpan ContentionTimeout = TimeSpan.FromSeconds(60);

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisIdempotencyService> _logger;

    public RedisIdempotencyService(
        IConnectionMultiplexer redis,
        ILogger<RedisIdempotencyService> logger)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IdempotencyResult<T>> RunOnceAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> work,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(work);

        var db = _redis.GetDatabase();
        var lockKey = LockKeyPrefix + key;
        var resultKey = ResultKeyPrefix + key;

        // Fast path: result already cached from an earlier invocation.
        var cached = await db.StringGetAsync(resultKey).ConfigureAwait(false);
        if (cached.HasValue)
        {
            return new IdempotencyResult<T>(Deserialize<T>(cached!), WasFirstRun: false);
        }

        // SET NX EX: only the first caller acquires the lock. TTL on the lock
        // matches the work-completion window — if the first caller crashes,
        // the lock auto-expires so the next caller can retry.
        var acquired = await db.StringSetAsync(
            lockKey,
            value: Environment.MachineName,
            expiry: ttl,
            when: When.NotExists).ConfigureAwait(false);

        if (acquired)
        {
            try
            {
                var value = await work(cancellationToken).ConfigureAwait(false);

                // Cache the success result for the remainder of the TTL window.
                await db.StringSetAsync(
                    resultKey,
                    Serialize(value),
                    expiry: ttl).ConfigureAwait(false);

                return new IdempotencyResult<T>(value, WasFirstRun: true);
            }
            catch
            {
                // Failure: release the lock so the next caller can retry.
                // Per the contract, we do NOT cache failures.
                await db.KeyDeleteAsync(lockKey).ConfigureAwait(false);
                throw;
            }
        }

        // Contention path: someone else is running the work. Poll for the
        // cached result until it arrives, the contention timeout fires, or
        // we get cancelled.
        var deadline = DateTime.UtcNow + ContentionTimeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);

            cached = await db.StringGetAsync(resultKey).ConfigureAwait(false);
            if (cached.HasValue)
            {
                return new IdempotencyResult<T>(Deserialize<T>(cached!), WasFirstRun: false);
            }

            // If the lock evaporated and there's still no result, the first
            // caller failed; loop back and try to acquire the lock ourselves.
            var stillLocked = await db.KeyExistsAsync(lockKey).ConfigureAwait(false);
            if (!stillLocked)
            {
                _logger.LogDebug(
                    "Idempotency lock {Key} released without a cached result; retrying as first caller.",
                    key);
                return await RunOnceAsync(key, work, ttl, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new TimeoutException(
            $"Timed out waiting for idempotent work behind key '{key}' (waited {ContentionTimeout.TotalSeconds:F0}s).");
    }

    private static string Serialize<T>(T value) =>
        JsonSerializer.Serialize(value);

    private static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json)
            ?? throw new InvalidOperationException(
                $"Idempotency cache entry deserialized to null for type {typeof(T).Name}.");
}
