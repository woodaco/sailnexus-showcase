using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Users;

/// <summary>
/// Keeps <see cref="ISubscriptionUsageTracker"/> honest. The tracker caches
/// per-user favorites / alerts / saved-search counts and the background
/// refresh only walks them every few minutes, so without this a user who
/// just saved a boat kept seeing the old "n/50" in the header (and the E2E
/// fixture endpoints, which write rows straight through the context, left
/// the counter stale for a whole scenario).
///
/// Rather than sprinkling invalidation calls over every manager, controller
/// and fixture that touches those three tables, the interceptor watches the
/// change tracker: whenever a save adds or removes a <see cref="UserFavorite"/>
/// or <see cref="SavedSearch"/>, or adds, removes or (de)activates an
/// <see cref="AlertSubscription"/>, the owning users' cache entries are
/// dropped after the save commits. The next read re-counts from the database.
/// </summary>
public sealed class SubscriptionUsageInvalidationInterceptor : SaveChangesInterceptor
{
    private readonly ISubscriptionUsageTracker _tracker;
    private readonly ILogger<SubscriptionUsageInvalidationInterceptor> _logger;

    // Pooled contexts are reused across requests and the interceptor is a
    // singleton, so the ids collected before a save are parked per context.
    private readonly ConditionalWeakTable<DbContext, HashSet<int>> _pending = new();

    public SubscriptionUsageInvalidationInterceptor(
        ISubscriptionUsageTracker tracker,
        ILogger<SubscriptionUsageInvalidationInterceptor> logger)
    {
        _tracker = tracker;
        _logger = logger;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        var ids = TakePending(eventData.Context);
        if (ids is { Count: > 0 } && eventData.Context is not null)
        {
            Invalidate(eventData.Context.Set<User>()
                .AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => u.AspNetUserId)
                .ToList());
        }
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        var ids = TakePending(eventData.Context);
        if (ids is { Count: > 0 } && eventData.Context is not null)
        {
            Invalidate(await eventData.Context.Set<User>()
                .AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => u.AspNetUserId)
                .ToListAsync(cancellationToken));
        }
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
        => TakePending(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        TakePending(eventData.Context);
        return Task.CompletedTask;
    }

    /// <summary>Internal user ids whose usage counts the tracked changes would alter.</summary>
    internal static HashSet<int> AffectedUserIds(ChangeTracker changeTracker)
    {
        var ids = new HashSet<int>();
        foreach (var entry in changeTracker.Entries())
        {
            switch (entry.Entity)
            {
                case UserFavorite favorite when entry.State is EntityState.Added or EntityState.Deleted:
                    ids.Add(favorite.UserId);
                    break;
                case SavedSearch search when entry.State is EntityState.Added or EntityState.Deleted:
                    ids.Add(search.UserId);
                    break;
                case AlertSubscription sub when entry.State is EntityState.Added or EntityState.Deleted
                    || (entry.State == EntityState.Modified && entry.Property(nameof(AlertSubscription.IsActive)).IsModified):
                    ids.Add(sub.UserId);
                    break;
            }
        }
        return ids;
    }

    private void Collect(DbContext? context)
    {
        if (context is null) return;
        var ids = AffectedUserIds(context.ChangeTracker);
        if (ids.Count == 0) return;
        _pending.AddOrUpdate(context, ids);
    }

    private HashSet<int>? TakePending(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var ids)) return null;
        _pending.Remove(context);
        return ids;
    }

    private void Invalidate(List<string> aspNetUserIds)
    {
        foreach (var id in aspNetUserIds)
        {
            _tracker.Invalidate(id);
        }
        _logger.LogDebug("Usage cache invalidated for {Count} user(s) after a favorites/alerts/saved-search write", aspNetUserIds.Count);
    }
}
