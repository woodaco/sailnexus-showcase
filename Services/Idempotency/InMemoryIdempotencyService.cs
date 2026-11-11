using System.Collections.Concurrent;
using System.Text.Json;

namespace SailNexus.Services.Idempotency;

/// <summary>
/// In-process idempotency for environments without Redis (unit tests, local
/// dev when distributed cache is the in-memory implementation). Single-process
/// only — does NOT dedupe across replicas. Production must use
/// <see cref="RedisIdempotencyService"/>.
/// </summary>
public sealed class InMemoryIdempotencyService : IIdempotencyService
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public async Task<IdempotencyResult<T>> RunOnceAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> work,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(work);

        if (TryGetCached<T>(key, out var existing))
        {
            return new IdempotencyResult<T>(existing!, WasFirstRun: false);
        }

        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Double-checked: another caller may have populated while we waited.
            if (TryGetCached<T>(key, out existing))
            {
                return new IdempotencyResult<T>(existing!, WasFirstRun: false);
            }

            var value = await work(cancellationToken).ConfigureAwait(false);
            _entries[key] = new Entry(Serialize(value), DateTime.UtcNow + ttl);
            return new IdempotencyResult<T>(value, WasFirstRun: true);
        }
        finally
        {
            semaphore.Release();
        }
    }

    private bool TryGetCached<T>(string key, out T? value)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            if (DateTime.UtcNow < entry.ExpiresAt)
            {
                value = Deserialize<T>(entry.SerializedValue);
                return true;
            }

            _entries.TryRemove(key, out _);
        }

        value = default;
        return false;
    }

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value);
    private static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json)
            ?? throw new InvalidOperationException(
                $"Idempotency cache entry deserialized to null for type {typeof(T).Name}.");

    private sealed record Entry(string SerializedValue, DateTime ExpiresAt);
}
