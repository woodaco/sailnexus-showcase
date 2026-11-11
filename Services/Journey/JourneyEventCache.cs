using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Primitives;
using SailNexus.DTOs.Journey;

namespace SailNexus.Services.Journey;

/// <summary>
/// In-memory journey event cache. Stores deduped, per-user collector
/// results for a short TTL so the four read paths
/// (<c>GetSummary</c>, <c>GetMilestones</c>, <c>GetInsights</c>, plus
/// recently-paged thread/boat queries) don't each repeat the full
/// 18-collector fan-out.
///
/// <para>
/// W8-5: keyed on <c>(aspNetUserId, boatListingId?, threadKey?)</c> so
/// per-boat thread reads are cached independently of the global summary.
/// Per-user invalidation is implemented via a
/// <see cref="CancellationTokenSource"/> registered as an expiration
/// token on every entry — flipping the token cancels every entry for
/// that user in O(1).
/// </para>
/// </summary>
public sealed class JourneyEventCache : IJourneyEventCache
{
    /// <summary>Shared TTL — short enough that occasional missed invalidations
    /// (e.g. a write that bypassed the broadcaster) don't linger.</summary>
    internal static readonly TimeSpan EntryTtl = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache _cache;
    private readonly ILogger<JourneyEventCache> _logger;

    // One CancellationTokenSource per user — flipping it cancels every
    // entry tied to that user. We replace the CTS on invalidation so the
    // next write registers a fresh token.
    private readonly Dictionary<string, CancellationTokenSource> _userTokens = new();
    private readonly object _userTokensLock = new();

    public JourneyEventCache(IMemoryCache cache, ILogger<JourneyEventCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public void InvalidateUser(string aspNetUserId)
    {
        if (string.IsNullOrEmpty(aspNetUserId)) return;
        CancellationTokenSource? cts;
        lock (_userTokensLock)
        {
            if (!_userTokens.Remove(aspNetUserId, out cts)) return;
        }
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Token already disposed by the cache eviction path — nothing to do.
        }
        finally
        {
            cts.Dispose();
        }
    }

    internal async Task<IReadOnlyList<JourneyEvent>> GetOrCreateAsync(
        string aspNetUserId,
        int? boatListingId,
        string? threadKey,
        Func<CancellationToken, Task<IReadOnlyList<JourneyEvent>>> factory,
        CancellationToken ct)
    {
        var key = BuildKey(aspNetUserId, boatListingId, threadKey);
        if (_cache.TryGetValue(key, out IReadOnlyList<JourneyEvent>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await factory(ct);
        var userToken = GetOrCreateUserToken(aspNetUserId);

        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = EntryTtl,
        };
        options.AddExpirationToken(new CancellationChangeToken(userToken.Token));
        _cache.Set(key, rows, options);
        return rows;
    }

    private CancellationTokenSource GetOrCreateUserToken(string aspNetUserId)
    {
        lock (_userTokensLock)
        {
            if (!_userTokens.TryGetValue(aspNetUserId, out var existing) || existing.IsCancellationRequested)
            {
                existing = new CancellationTokenSource();
                _userTokens[aspNetUserId] = existing;
            }
            return existing;
        }
    }

    internal static string BuildKey(string aspNetUserId, int? boatListingId, string? threadKey) =>
        $"journey:{aspNetUserId}:b={boatListingId?.ToString() ?? "-"}:t={threadKey ?? "-"}";
}
