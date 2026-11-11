using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace SailNexus.Infrastructure;

/// <summary>
/// S04 (FIND-106): a unit of database work that joins the caller's transaction when one is
/// open and owns one otherwise.
/// <list type="bullet">
///   <item><b>Ambient:</b> the Stripe webhook pipeline opens one transaction per event (handler
///   work plus the <c>ProcessedStripeEvents</c> marker). A handler that used to open its own
///   transaction runs inside it instead, under a savepoint, so its work commits — or rolls
///   back — together with the marker. EF cannot nest <c>BeginTransaction</c>.</item>
///   <item><b>Owned:</b> called outside any transaction (a direct service call, a test), it
///   behaves as before: execution strategy, begin, commit on success, roll back on throw.</item>
/// </list>
/// A body that decides not to write anything calls <see cref="AmbientTransactionScope.RollbackAsync"/>
/// (the whole owned transaction, or back to the savepoint in the ambient case) and returns.
/// <para>
/// Side effects that must only happen once the work is durable (metrics counters) go through
/// <see cref="AfterCommitAsync"/>: they run after the outermost commit and are dropped with the
/// work on a rollback, a rollback to the scope's savepoint, or an execution-strategy retry, so a
/// rolled-back or redelivered event is never counted twice.
/// </para>
/// </summary>
public static class AmbientTransaction
{
    private static readonly ConditionalWeakTable<IDbContextTransaction, List<Func<Task>>> PendingAfterCommit = new();

    /// <summary>
    /// Runs <paramref name="action"/> once the current transaction commits, or now when none is
    /// open. Dropped when the transaction (or the enclosing savepoint scope) rolls back. The
    /// transaction's owner runs the queue: <see cref="RunAsync{T}"/> for an owned transaction,
    /// or a caller that began its own via <see cref="TakeAfterCommit"/> +
    /// <see cref="RunAfterCommitAsync"/>.
    /// </summary>
    public static Task AfterCommitAsync(DatabaseFacade database, Func<Task> action)
    {
        var transaction = database.CurrentTransaction;
        if (transaction == null)
        {
            return action();
        }

        PendingAfterCommit.GetValue(transaction, _ => new List<Func<Task>>()).Add(action);
        return Task.CompletedTask;
    }

    /// <summary>Removes and returns the actions queued against <paramref name="transaction"/>.</summary>
    public static IReadOnlyList<Func<Task>> TakeAfterCommit(IDbContextTransaction transaction)
    {
        if (PendingAfterCommit.TryGetValue(transaction, out var actions))
        {
            PendingAfterCommit.Remove(transaction);
            return actions;
        }

        return Array.Empty<Func<Task>>();
    }

    /// <summary>Runs actions taken from a committed transaction, in the order they were queued.</summary>
    public static async Task RunAfterCommitAsync(IReadOnlyList<Func<Task>> actions)
    {
        foreach (var action in actions)
        {
            await action();
        }
    }

    internal static int PendingCount(IDbContextTransaction transaction) =>
        PendingAfterCommit.TryGetValue(transaction, out var actions) ? actions.Count : 0;

    internal static void TruncatePending(IDbContextTransaction transaction, int count)
    {
        if (PendingAfterCommit.TryGetValue(transaction, out var actions) && actions.Count > count)
        {
            actions.RemoveRange(count, actions.Count - count);
        }
    }

    public static async Task<T> RunAsync<T>(DatabaseFacade database, Func<AmbientTransactionScope, Task<T>> work)
    {
        var ambient = database.CurrentTransaction;
        if (ambient != null)
        {
            string? savepoint = null;
            if (ambient.SupportsSavepoints)
            {
                // SQL Server caps savepoint names at 32 characters.
                savepoint = "sn_" + Guid.NewGuid().ToString("N")[..20];
                await ambient.CreateSavepointAsync(savepoint);
            }

            var nested = new AmbientTransactionScope(ambient, savepoint, owned: false, PendingCount(ambient));
            try
            {
                return await work(nested);
            }
            catch
            {
                await TryRollbackAsync(nested);
                throw;
            }
        }

        var strategy = database.CreateExecutionStrategy();
        IReadOnlyList<Func<Task>> afterCommit = Array.Empty<Func<Task>>();
        var committed = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await database.BeginTransactionAsync();
            var owned = new AmbientTransactionScope(transaction, savepoint: null, owned: true, pendingAtStart: 0);
            try
            {
                var result = await work(owned);
                await owned.CommitAsync();
                // Taken inside the attempt that committed: a failed attempt's queue died with
                // its transaction. Run outside the strategy, so an action's failure cannot
                // retry work that already committed.
                afterCommit = TakeAfterCommit(transaction);
                return result;
            }
            catch
            {
                await TryRollbackAsync(owned);
                throw;
            }
        });
        await RunAfterCommitAsync(afterCommit);
        return committed;
    }

    /// <summary>
    /// Undo on the failure path must not mask the original exception: a failed statement can
    /// doom the transaction so a savepoint rollback throws too. The owner's rollback (or the
    /// transaction's disposal) still discards everything.
    /// </summary>
    private static async Task TryRollbackAsync(AmbientTransactionScope scope)
    {
        try
        {
            await scope.RollbackAsync();
        }
        catch
        {
            // Swallowed deliberately: the caller rethrows the original exception.
        }
    }

    public static Task RunAsync(DatabaseFacade database, Func<AmbientTransactionScope, Task> work) =>
        RunAsync<bool>(database, async scope =>
        {
            await work(scope);
            return true;
        });
}

/// <summary>The handle an <see cref="AmbientTransaction"/> body gets.</summary>
public sealed class AmbientTransactionScope
{
    private readonly IDbContextTransaction _transaction;
    private readonly string? _savepoint;
    private readonly int _pendingAtStart;
    private bool _completed;

    internal AmbientTransactionScope(IDbContextTransaction transaction, string? savepoint, bool owned, int pendingAtStart)
    {
        _transaction = transaction;
        _savepoint = savepoint;
        _pendingAtStart = pendingAtStart;
        IsOwned = owned;
    }

    /// <summary>True when this scope began (and will commit) the transaction.</summary>
    public bool IsOwned { get; }

    internal async Task CommitAsync()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        if (IsOwned)
        {
            await _transaction.CommitAsync();
        }
    }

    /// <summary>
    /// Discards this scope's writes: the whole transaction when owned; back to the scope's
    /// savepoint when joined (a provider without savepoints cannot, and the enclosing owner's
    /// rollback on failure is then the only undo). After-commit actions queued inside this scope
    /// are dropped whenever its writes are (not in the no-savepoint case, where the writes may
    /// still commit with the owner). Idempotent.
    /// </summary>
    public async Task RollbackAsync()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        if (IsOwned || _savepoint != null)
        {
            AmbientTransaction.TruncatePending(_transaction, _pendingAtStart);
        }

        if (IsOwned)
        {
            await _transaction.RollbackAsync();
        }
        else if (_savepoint != null)
        {
            await _transaction.RollbackToSavepointAsync(_savepoint);
        }
    }
}
