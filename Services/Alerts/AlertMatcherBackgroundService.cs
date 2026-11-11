using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts.Matchers;
using SailNexus.Services.DomainEvents;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Drains the <see cref="CatalogDomainEvent"/> outbox and produces
/// <see cref="NotificationEvent"/> rows via per-Kind
/// <see cref="IAlertMatchStrategy"/> implementations.
///
/// Lifecycle: started at host startup. Polls the outbox every 5 seconds with
/// a batch size of 200, and also wakes on <see cref="IOutboxNotifier"/> signal
/// for sub-second latency on the real-time fast path. Writes back to the
/// outbox row (<see cref="CatalogDomainEventStatus.Processed"/> or
/// <see cref="CatalogDomainEventStatus.Failed"/>) and aggregates events per
/// matching run into a single transaction.
///
/// </summary>
public sealed class AlertMatcherBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly ILogger<AlertMatcherBackgroundService> _logger;

    private const int BatchSize = 200;
    private const int MaxFailureAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(15);

    public AlertMatcherBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOutboxNotifier outboxNotifier,
        ILogger<AlertMatcherBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _outboxNotifier = outboxNotifier;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AlertMatcherBackgroundService starting (V2 alert pipeline)");

        try { await Task.Delay(StartupDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await DrainOnceAsync(stoppingToken);

                // If we processed a full batch, immediately loop again; there's
                // likely more to do. Otherwise wait for the next tick or a
                // KickDrain signal.
                if (processed < BatchSize)
                {
                    await WaitForNextTick(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in AlertMatcher drain loop");
                await WaitForNextTick(stoppingToken);
            }
        }

        _logger.LogInformation("AlertMatcherBackgroundService stopping");
    }

    /// <summary>
    /// Wait up to <see cref="PollInterval"/> for either the stopping token to
    /// fire or the outbox notifier to kick.
    /// </summary>
    private async Task WaitForNextTick(CancellationToken stoppingToken)
    {
        _outboxNotifier.Consume();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var delayTask = Task.Delay(PollInterval, linked.Token);
        var signalTask = Task.Run(() =>
        {
            WaitHandle.WaitAny(new[] { _outboxNotifier.WaitHandle, linked.Token.WaitHandle });
        }, linked.Token);
        await Task.WhenAny(delayTask, signalTask);
        linked.Cancel();
    }

    /// <summary>
    /// Drain up to one batch of pending events. Returns the count processed
    /// (including those that failed and were re-queued / terminally failed).
    /// </summary>
    private async Task<int> DrainOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var strategies = scope.ServiceProvider.GetServices<IAlertMatchStrategy>()
            .ToDictionary(s => s.Kind);

        var batch = await context.CatalogDomainEvents
            .Where(e => e.Status == CatalogDomainEventStatus.Pending)
            .OrderBy(e => e.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (batch.Count == 0) return 0;

        _logger.LogDebug("AlertMatcher draining {Count} events", batch.Count);

        foreach (var evt in batch)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                var produced = new List<NotificationEvent>();
                var kinds = EventKindRouter.RoutesFor(evt.EventType);
                foreach (var kind in kinds)
                {
                    if (!strategies.TryGetValue(kind, out var strategy)) continue;
                    try
                    {
                        var notifications = await strategy.MatchAsync(evt, cancellationToken);
                        produced.AddRange(notifications);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            "Matcher strategy {Kind} failed for event {EventId} — other kinds continue",
                            kind, evt.Id);
                    }
                }

                foreach (var n in produced)
                {
                    // Attach per-channel delivery rows. Preference resolution
                    // happens at DISPATCH time, not here — we create all four
                    // channel rows in Pending state and let the dispatcher
                    // decide whether to send / skip / batch each one.
                    context.NotificationEvents.Add(n);
                }

                evt.Status = CatalogDomainEventStatus.Processed;
                evt.ProcessedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                evt.AttemptCount++;
                evt.LastError = ex.Message;
                if (evt.AttemptCount >= MaxFailureAttempts)
                {
                    evt.Status = CatalogDomainEventStatus.Failed;
                    _logger.LogError(ex, "CatalogDomainEvent {EventId} terminally failed after {Attempts} attempts",
                        evt.Id, evt.AttemptCount);
                }
                else
                {
                    _logger.LogWarning(ex,
                        "CatalogDomainEvent {EventId} failed (attempt {Attempts}/{Max}) — will retry",
                        evt.Id, evt.AttemptCount, MaxFailureAttempts);
                }
            }
        }

        // Save NotificationEvents + outbox state in a single transaction.
        // Unique index on (AlertSubscriptionId, DedupKey) will swallow any
        // idempotent re-inserts via DbUpdateException handled below.
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException dup) when (IsUniqueConstraintViolation(dup))
        {
            // Idempotency collision — retry one-by-one so one bad apple
            // doesn't spoil the batch.
            _logger.LogDebug("Dedup collision in matcher batch — retrying events individually");
            await SaveIndividuallyAsync(context, cancellationToken);
        }

        return batch.Count;
    }

    private async Task SaveIndividuallyAsync(SailboatNexusContext context, CancellationToken cancellationToken)
    {
        // Detach duplicate NotificationEvents so they don't block unrelated writes.
        var notifications = context.ChangeTracker.Entries<NotificationEvent>()
            .Where(e => e.State == EntityState.Added)
            .ToList();
        foreach (var entry in notifications)
        {
            context.Entry(entry.Entity).State = EntityState.Detached;
            try
            {
                context.NotificationEvents.Add(entry.Entity);
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                context.Entry(entry.Entity).State = EntityState.Detached;
                _logger.LogDebug("Skipping duplicate NotificationEvent for sub {SubId} / dedup {Key}",
                    entry.Entity.AlertSubscriptionId, entry.Entity.DedupKey);
            }
        }

        // Save the remaining non-notification state (CatalogDomainEvent updates,
        // audit rows, etc.).
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "Non-notification save failed during individual retry loop");
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        // SQL Server error numbers 2601 (duplicate key in unique index) and
        // 2627 (unique constraint). Both correspond to our (AlertSubscriptionId,
        // DedupKey) unique index.
        var sqlEx = ex.InnerException as Microsoft.Data.SqlClient.SqlException;
        return sqlEx is not null && (sqlEx.Number == 2601 || sqlEx.Number == 2627);
    }
}
