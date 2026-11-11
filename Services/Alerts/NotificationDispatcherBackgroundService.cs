using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts.Channels;

namespace SailNexus.Services.Alerts;

/// <summary>
/// Second V2 background service. Scans <see cref="NotificationDelivery"/>
/// rows in <see cref="DeliveryStatus.Pending"/> state with elapsed
/// <c>NextAttemptAt</c>, resolves the channel adapter + user config, and
/// fans out.
///
/// Notification events produced by the matcher DO NOT come with per-channel
/// delivery rows yet — this service materializes them on first scan by
/// running the 3-level preference resolver for (user, subscription, severity)
/// and creating one <see cref="NotificationDelivery"/> row per channel that
/// should fire. Subsequent scans drive the retry loop for rows in
/// Pending state.
///
/// Digest-batched deliveries (<c>DigestBatchId IS NOT NULL</c>) are handled
/// by the separate <c>DigestFlushJob</c> — not this service.
/// </summary>
public sealed class NotificationDispatcherBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationDispatcherBackgroundService> _logger;

    private const int BatchSize = 100;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(20);

    // Exponential backoff schedule: 30s, 2m, 10m, 1h, 6h
    private static readonly TimeSpan[] RetryBackoff =
    {
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(2),
        TimeSpan.FromMinutes(10),
        TimeSpan.FromHours(1),
        TimeSpan.FromHours(6)
    };

    public NotificationDispatcherBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationDispatcherBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationDispatcherBackgroundService starting (V2 alert pipeline)");

        try { await Task.Delay(StartupDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var materialized = await MaterializeDeliveriesAsync(stoppingToken);
                var dispatched = await DispatchPendingAsync(stoppingToken);

                if (materialized + dispatched == 0)
                {
                    await Task.Delay(PollInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in NotificationDispatcher loop");
                try { await Task.Delay(PollInterval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _logger.LogInformation("NotificationDispatcherBackgroundService stopping");
    }

    private async Task<int> MaterializeDeliveriesAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var resolver = scope.ServiceProvider.GetRequiredService<IPreferenceResolver>();

        var candidates = await context.NotificationEvents
            .Where(e => !context.NotificationDeliveries.Any(d => d.NotificationEventId == e.Id))
            .OrderBy(e => e.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0) return 0;

        // Batch-load subscriptions and preferences keyed by user id for the
        // resolved set.
        var subIds = candidates.Where(c => c.AlertSubscriptionId.HasValue)
            .Select(c => c.AlertSubscriptionId!.Value)
            .Distinct()
            .ToList();
        var userIds = candidates.Select(c => c.UserId).Distinct().ToList();

        var subs = subIds.Count > 0
            ? await context.AlertSubscriptions
                .IgnoreQueryFilters() // include soft-deleted subs — we still render their events
                .Where(s => subIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, cancellationToken)
            : new Dictionary<int, AlertSubscription>();

        var prefs = await context.NotificationPreferences
            .Where(p => userIds.Contains(p.UserId))
            .ToDictionaryAsync(p => p.UserId, cancellationToken);

        // Per-user-per-channel send counts from the past 24h, used to enforce
        // the merged MaxPerDay preference. Counts include rows we're about to
        // create in this batch via an in-memory increment below — otherwise a
        // single materialization wave could push a user past their cap.
        var since = DateTime.UtcNow.AddHours(-24);
        var sentCounts = await (
            from d in context.NotificationDeliveries
            join e in context.NotificationEvents on d.NotificationEventId equals e.Id
            where userIds.Contains(e.UserId)
                && (d.Status == DeliveryStatus.Sent || d.Status == DeliveryStatus.Pending)
                && (d.SentAt >= since || d.FirstAttemptAt >= since)
            group new { d.Channel } by new { e.UserId, d.Channel } into g
            select new { g.Key.UserId, g.Key.Channel, Count = g.Count() }
        ).ToListAsync(cancellationToken);
        var sentByUserChannel = sentCounts.ToDictionary(
            x => (x.UserId, x.Channel),
            x => x.Count);

        var materialized = 0;
        foreach (var evt in candidates)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var userPrefs = prefs.TryGetValue(evt.UserId, out var p)
                ? p
                : new NotificationPreferences { UserId = evt.UserId, TimeZone = "UTC" };

            AlertSubscription? sub = null;
            if (evt.AlertSubscriptionId.HasValue && subs.TryGetValue(evt.AlertSubscriptionId.Value, out var s))
            {
                sub = s;
            }

            // If the subscription is gone (e.g., digest parent row or archived),
            // fall back to a minimal synthetic subscription so the resolver can
            // still run — the user's global prefs still apply.
            sub ??= new AlertSubscription
            {
                Id = 0,
                UserId = evt.UserId,
                Kind = evt.Kind,
                CriteriaJson = "{}",
                PreferencesOverrideJson = null
            };

            var resolved = resolver.Resolve(userPrefs, sub, evt.Severity, evt.CreatedAt);

            if (!resolved.AnyChannelEnabled)
            {
                // Even with everything suppressed, create a single skipped
                // inbox row so the audit trail shows the decision.
                context.NotificationDeliveries.Add(new NotificationDelivery
                {
                    NotificationEventId = evt.Id,
                    Channel = DeliveryChannel.Inbox,
                    Status = DeliveryStatus.Suppressed,
                    SkipReason = resolved.SuppressedBySeverity
                        ? "severity_below_floor"
                        : "all_channels_disabled",
                    FirstAttemptAt = DateTime.UtcNow,
                    LastAttemptAt = DateTime.UtcNow
                });
                materialized++;
                continue;
            }

            // Create one delivery row per enabled channel. Inbox + SMS are
            // always instant. Email / push can be digest-batched or held for
            // quiet hours; in those cases we attach the delivery to a
            // DigestBatch row so the flush job — not the instant dispatcher —
            // owns the send.
            //
            // MaxPerDay enforcement happens here per channel: any user-channel
            // bucket already at or above the cap gets a Suppressed row instead
            // of a Pending one. Inbox is excluded from the cap because the
            // inbox is the user's authoritative history — silently dropping
            // inbox rows would hide the cap from the user with no recourse.
            if (resolved.Inbox)
            {
                // Inbox never digests — a notification in the user's inbox is
                // already visible; digest only affects the outgoing ping.
                context.NotificationDeliveries.Add(NewDelivery(evt.Id, DeliveryChannel.Inbox, null));
            }
            if (resolved.Email)
            {
                var delivery = IsRateLimited(evt.UserId, DeliveryChannel.Email, resolved.MaxPerDay, sentByUserChannel)
                    ? BuildRateLimitedDelivery(evt.Id, DeliveryChannel.Email)
                    : await BuildChannelDeliveryAsync(
                        context, evt, userPrefs, DeliveryChannel.Email,
                        resolved.EmailFrequency, resolved.HoldForQuietHours,
                        resolved.QuietHoursHoldUntilUtc, resolved.EmailDigestHour,
                        cancellationToken);
                context.NotificationDeliveries.Add(delivery);
                if (delivery.Status == DeliveryStatus.Pending)
                    IncrementCount(evt.UserId, DeliveryChannel.Email, sentByUserChannel);
            }
            if (resolved.Push)
            {
                var delivery = IsRateLimited(evt.UserId, DeliveryChannel.Push, resolved.MaxPerDay, sentByUserChannel)
                    ? BuildRateLimitedDelivery(evt.Id, DeliveryChannel.Push)
                    : await BuildChannelDeliveryAsync(
                        context, evt, userPrefs, DeliveryChannel.Push,
                        resolved.PushFrequency, resolved.HoldForQuietHours,
                        resolved.QuietHoursHoldUntilUtc, preferredDigestHour: 9,
                        cancellationToken);
                context.NotificationDeliveries.Add(delivery);
                if (delivery.Status == DeliveryStatus.Pending)
                    IncrementCount(evt.UserId, DeliveryChannel.Push, sentByUserChannel);
            }
            if (resolved.Sms)
            {
                // SMS is urgent-only by design and never digests.
                var delivery = IsRateLimited(evt.UserId, DeliveryChannel.Sms, resolved.MaxPerDay, sentByUserChannel)
                    ? BuildRateLimitedDelivery(evt.Id, DeliveryChannel.Sms)
                    : NewDelivery(evt.Id, DeliveryChannel.Sms, null);
                context.NotificationDeliveries.Add(delivery);
                if (delivery.Status == DeliveryStatus.Pending)
                    IncrementCount(evt.UserId, DeliveryChannel.Sms, sentByUserChannel);
            }

            materialized++;
        }

        if (materialized > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogDebug("Materialized deliveries for {Count} notification events", materialized);
        }

        return materialized;
    }

    private async Task<int> DispatchPendingAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var configResolver = scope.ServiceProvider.GetRequiredService<IChannelConfigResolver>();
        var adapters = scope.ServiceProvider.GetServices<INotificationChannelAdapter>()
            .ToDictionary(a => a.Channel);

        var now = DateTime.UtcNow;

        // Join via navigation-free query so projection is lean.
        var due = await (
            from d in context.NotificationDeliveries
            join e in context.NotificationEvents on d.NotificationEventId equals e.Id
            where d.Status == DeliveryStatus.Pending
                  && d.DigestBatchId == null
                  && (d.NextAttemptAt == null || d.NextAttemptAt <= now)
            orderby e.Severity descending, d.Id
            select new { Delivery = d, Event = e })
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (due.Count == 0) return 0;

        var dispatched = 0;
        foreach (var row in due)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var delivery = row.Delivery;
            var evt = row.Event;

            if (!adapters.TryGetValue(delivery.Channel, out var adapter))
            {
                delivery.Status = DeliveryStatus.Failed;
                delivery.LastError = $"no_adapter_for_channel_{delivery.Channel}";
                delivery.LastAttemptAt = DateTime.UtcNow;
                continue;
            }

            var cfg = await configResolver.GetAsync(evt.UserId, cancellationToken);
            if (cfg is null)
            {
                delivery.Status = DeliveryStatus.Failed;
                delivery.LastError = "user_config_unresolved";
                delivery.LastAttemptAt = DateTime.UtcNow;
                continue;
            }

            delivery.AttemptCount++;
            delivery.LastAttemptAt = DateTime.UtcNow;
            delivery.FirstAttemptAt ??= delivery.LastAttemptAt;

            ChannelSendResult result;
            try
            {
                result = await adapter.SendAsync(evt, cfg, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Adapter {Channel} threw for event {EventId}", delivery.Channel, evt.Id);
                result = ChannelSendResult.TransientFailure($"adapter_exception: {ex.Message}");
            }

            if (result.Success)
            {
                delivery.Status = !string.IsNullOrEmpty(result.SkipReason)
                    ? DeliveryStatus.Suppressed
                    : DeliveryStatus.Sent;
                delivery.SentAt = DateTime.UtcNow;
                delivery.ProviderMessageId = result.ProviderMessageId;
                delivery.SkipReason = result.SkipReason;
                delivery.LastError = null;
            }
            else if (result.ErrorCode == "PERMANENT")
            {
                delivery.Status = DeliveryStatus.Failed;
                delivery.LastError = result.ErrorMessage;
            }
            else
            {
                // Transient failure — schedule next attempt or fail terminally.
                if (delivery.AttemptCount >= MaxAttempts)
                {
                    delivery.Status = DeliveryStatus.Failed;
                    delivery.LastError = $"max_attempts_exhausted: {result.ErrorMessage}";
                }
                else
                {
                    delivery.LastError = result.ErrorMessage;
                    var backoff = RetryBackoff[Math.Min(delivery.AttemptCount - 1, RetryBackoff.Length - 1)];
                    delivery.NextAttemptAt = DateTime.UtcNow + backoff;
                }
            }

            dispatched++;
        }

        await context.SaveChangesAsync(cancellationToken);
        configResolver.ClearCache();

        if (dispatched > 0)
            _logger.LogDebug("Dispatched {Count} notification deliveries", dispatched);

        return dispatched;
    }

    private static NotificationDelivery NewDelivery(long notificationEventId, DeliveryChannel channel, DateTime? nextAttemptAt) =>
        new()
        {
            NotificationEventId = notificationEventId,
            Channel = channel,
            Status = DeliveryStatus.Pending,
            AttemptCount = 0,
            NextAttemptAt = nextAttemptAt
        };

    private static NotificationDelivery BuildRateLimitedDelivery(long notificationEventId, DeliveryChannel channel) =>
        new()
        {
            NotificationEventId = notificationEventId,
            Channel = channel,
            Status = DeliveryStatus.Suppressed,
            SkipReason = "rate_limited_user_max_per_day",
            FirstAttemptAt = DateTime.UtcNow,
            LastAttemptAt = DateTime.UtcNow,
        };

    private static bool IsRateLimited(
        int userId,
        DeliveryChannel channel,
        int? maxPerDay,
        Dictionary<(int UserId, DeliveryChannel Channel), int> counts)
    {
        if (maxPerDay is not int cap || cap <= 0) return false;
        var current = counts.TryGetValue((userId, channel), out var c) ? c : 0;
        return current >= cap;
    }

    private static void IncrementCount(
        int userId,
        DeliveryChannel channel,
        Dictionary<(int UserId, DeliveryChannel Channel), int> counts)
    {
        var key = (userId, channel);
        counts[key] = counts.TryGetValue(key, out var c) ? c + 1 : 1;
    }

    /// <summary>
    /// Build a <see cref="NotificationDelivery"/> row for a channel that may
    /// be instant, digest-batched, or held for quiet hours. Digest batching
    /// uses <see cref="GetOrCreateOpenDigestBatchAsync"/> to attach the delivery
    /// to a shared <see cref="DigestBatch"/> row for the user+channel+frequency.
    /// Instant deliveries return with <c>DigestBatchId = null</c>.
    /// </summary>
    private async Task<NotificationDelivery> BuildChannelDeliveryAsync(
        SailboatNexusContext context,
        NotificationEvent evt,
        NotificationPreferences userPrefs,
        DeliveryChannel channel,
        DigestFrequency frequency,
        bool holdForQuietHours,
        DateTime? quietHoursHoldUntilUtc,
        byte preferredDigestHour,
        CancellationToken cancellationToken)
    {
        // Quiet-hours hold takes precedence — it's effectively a
        // "one-shot digest" bucket keyed by the end-of-quiet-hours timestamp.
        if (holdForQuietHours && quietHoursHoldUntilUtc.HasValue)
        {
            var holdBatch = await GetOrCreateOpenDigestBatchAsync(
                context,
                userPrefs.UserId,
                channel,
                DigestFrequency.QuietHoursHold,
                quietHoursHoldUntilUtc.Value,
                cancellationToken);
            holdBatch.EventCount++;
            return new NotificationDelivery
            {
                NotificationEventId = evt.Id,
                Channel = channel,
                Status = DeliveryStatus.Batched,
                AttemptCount = 0,
                // Set the navigation — EF resolves the FK at save time even
                // when the parent batch is newly-added (Id = 0) in the same save.
                DigestBatch = holdBatch
            };
        }

        if (frequency == DigestFrequency.Instant)
        {
            return NewDelivery(evt.Id, channel, null);
        }

        // Recurring digest — compute the next flush window and get-or-create
        // the open batch for (user, channel, frequency).
        var flushAtUtc = ComputeDigestFlushAtUtc(userPrefs, frequency, preferredDigestHour, DateTime.UtcNow);
        var batch = await GetOrCreateOpenDigestBatchAsync(
            context,
            userPrefs.UserId,
            channel,
            frequency,
            flushAtUtc,
            cancellationToken);
        batch.EventCount++;
        return new NotificationDelivery
        {
            NotificationEventId = evt.Id,
            Channel = channel,
            Status = DeliveryStatus.Batched,
            AttemptCount = 0,
            DigestBatch = batch
        };
    }

    /// <summary>
    /// Returns the tracked <see cref="DigestBatch"/> row for the
    /// (user, channel, frequency) tuple, creating one if none is currently
    /// open. Leaves batches with already-elapsed flush times alone so the
    /// flush job picks them up on its next tick.
    /// </summary>
    private static async Task<DigestBatch> GetOrCreateOpenDigestBatchAsync(
        SailboatNexusContext context,
        int userId,
        DeliveryChannel channel,
        DigestFrequency frequency,
        DateTime flushAtUtc,
        CancellationToken cancellationToken)
    {
        // Look for an already-tracked batch in the change tracker first to
        // avoid creating duplicates across multiple events in the same batch.
        var tracked = context.ChangeTracker.Entries<DigestBatch>()
            .Select(e => e.Entity)
            .FirstOrDefault(b =>
                b.UserId == userId
                && b.Channel == channel
                && b.Frequency == frequency
                && b.Status == DigestStatus.Open
                && b.FlushAt > DateTime.UtcNow);
        if (tracked != null) return tracked;

        // Then query the database.
        var existing = await context.DigestBatches
            .FirstOrDefaultAsync(b =>
                b.UserId == userId
                && b.Channel == channel
                && b.Frequency == frequency
                && b.Status == DigestStatus.Open
                && b.FlushAt > DateTime.UtcNow,
                cancellationToken);
        if (existing != null) return existing;

        var batch = new DigestBatch
        {
            UserId = userId,
            Channel = channel,
            Frequency = frequency,
            OpenedAt = DateTime.UtcNow,
            FlushAt = flushAtUtc,
            Status = DigestStatus.Open,
            EventCount = 0
        };
        context.DigestBatches.Add(batch);
        return batch;
    }

    /// <summary>
    /// Compute the next flush time for a recurring digest in the user's
    /// timezone, converted back to UTC for storage.
    /// - <see cref="DigestFrequency.Hourly"/>: next top-of-hour.
    /// - <see cref="DigestFrequency.Daily"/>: next <c>preferredDigestHour</c> local.
    /// - <see cref="DigestFrequency.Weekly"/>: next Monday at <c>preferredDigestHour</c> local.
    /// </summary>
    private DateTime ComputeDigestFlushAtUtc(
        NotificationPreferences prefs,
        DigestFrequency frequency,
        byte preferredDigestHour,
        DateTime nowUtc)
    {
        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(prefs.TimeZone ?? "UTC"); }
        catch (Exception ex) { _logger.LogWarning(ex, "Failed to parse timezone '{TimeZone}', using UTC", prefs.TimeZone); tz = TimeZoneInfo.Utc; }

        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), tz);
        DateTime localFlush = frequency switch
        {
            DigestFrequency.Hourly => new DateTime(localNow.Year, localNow.Month, localNow.Day, localNow.Hour, 0, 0, DateTimeKind.Unspecified).AddHours(1),
            DigestFrequency.Daily => NextLocalOccurrenceAtHour(localNow, preferredDigestHour),
            DigestFrequency.Weekly => NextLocalWeekday(localNow, DayOfWeek.Monday, preferredDigestHour),
            _ => localNow.AddHours(1)
        };
        return TimeZoneInfo.ConvertTimeToUtc(localFlush, tz);
    }

    private static DateTime NextLocalOccurrenceAtHour(DateTime localNow, int hour)
    {
        var today = new DateTime(localNow.Year, localNow.Month, localNow.Day, hour, 0, 0, DateTimeKind.Unspecified);
        return localNow < today ? today : today.AddDays(1);
    }

    private static DateTime NextLocalWeekday(DateTime localNow, DayOfWeek targetDay, int hour)
    {
        var daysUntil = ((int)targetDay - (int)localNow.DayOfWeek + 7) % 7;
        var candidate = new DateTime(localNow.Year, localNow.Month, localNow.Day, hour, 0, 0, DateTimeKind.Unspecified)
            .AddDays(daysUntil);
        if (daysUntil == 0 && localNow >= candidate) candidate = candidate.AddDays(7);
        return candidate;
    }
}
