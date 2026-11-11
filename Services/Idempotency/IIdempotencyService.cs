namespace SailNexus.Services.Idempotency;

/// <summary>
/// Server-side idempotency primitive: run a unit of work at most once per
/// (key, ttl) window across the cluster. The first caller executes <paramref name="work"/>
/// and the result is cached; subsequent callers within the window receive the
/// cached result without re-invoking the work.
///
/// Used to dedupe Python -> .NET callback re-deliveries, accidental double
/// clicks on admin actions (re-cluster), and any other write that must not
/// double-apply under retry.
/// </summary>
public interface IIdempotencyService
{
    /// <summary>
    /// Execute <paramref name="work"/> exactly once for the given <paramref name="key"/>
    /// within <paramref name="ttl"/>. The first invocation runs the work and caches
    /// its return value; subsequent invocations with the same key return the cached
    /// value without re-invoking.
    /// </summary>
    /// <remarks>
    /// Implementations MUST NOT cache failed results — if <paramref name="work"/>
    /// throws, the lock is released and the next caller retries. This is the
    /// "happy-path-only caching" idempotency pattern: dedupe successes, allow
    /// retries on failure.
    /// </remarks>
    /// <param name="key">Idempotency key. Must be globally unique per logical action.</param>
    /// <param name="work">The work to execute exactly once.</param>
    /// <param name="ttl">How long to remember the cached result.</param>
    /// <param name="cancellationToken">Cancellation token forwarded to the work.</param>
    /// <typeparam name="T">Result type. Must be JSON-serializable.</typeparam>
    Task<IdempotencyResult<T>> RunOnceAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> work,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Outcome of an idempotent run. <see cref="WasFirstRun"/> distinguishes the
/// caller that actually executed the work from callers that hit the cache.
/// </summary>
public sealed record IdempotencyResult<T>(T Value, bool WasFirstRun);
