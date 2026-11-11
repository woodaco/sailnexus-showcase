using System.Collections.Concurrent;

namespace SailNexus.Services.Users;

/// <summary>
/// Singleton concurrent-dictionary cache backing <see cref="ISubscriptionUsageTracker"/>.
/// Identical semantics to the old <c>ConcurrentDictionary&lt;string, UserUsageMetrics&gt;</c>
/// the SubscriptionManagementService god-class kept on itself; the background
/// refresh that used to fire on the class's internal <c>Timer</c> now lives in
/// <see cref="SubscriptionUsageTrackerHostedService"/>.
/// </summary>
public sealed class SubscriptionUsageTracker : ISubscriptionUsageTracker
{
    private readonly ConcurrentDictionary<string, UserUsageMetrics> _cache = new();

    public UserUsageMetrics? TryGet(string aspNetUserId)
    {
        return _cache.TryGetValue(aspNetUserId, out var metrics) ? metrics : null;
    }

    public void Set(string aspNetUserId, UserUsageMetrics metrics)
    {
        _cache[aspNetUserId] = metrics;
    }

    public void Invalidate(string aspNetUserId)
    {
        _cache.TryRemove(aspNetUserId, out _);
    }

    public void Clear()
    {
        _cache.Clear();
    }
}
