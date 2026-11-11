using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Notifications;
using SailNexus.Services.Alerts.Channels;

namespace SailNexus.Jobs;

/// <summary>
/// Flushes open <see cref="DigestBatch"/> rows whose <c>FlushAt</c> timestamp
/// has elapsed. For each due batch, loads the attached
/// <see cref="NotificationEvent"/> set via the joined
/// <see cref="NotificationDelivery"/> rows, calls the channel adapter's
/// digest send method, and reconciles state on success/failure.
///
/// Registered as a Hangfire recurring job on <c>*/5 * * * *</c> (every 5
/// minutes) on the <c>alerts</c> queue. Handles hourly/daily/weekly digests
/// as well as the <see cref="DigestFrequency.QuietHoursHold"/> pseudo-digest
/// used when a delivery is held until the user's quiet hours end.
/// </summary>
public class DigestFlushJob
{
    private readonly SailboatNexusContext _context;
    private readonly IChannelConfigResolver _configResolver;
    private readonly IEnumerable<INotificationChannelAdapter> _adapters;
    private readonly ILogger<DigestFlushJob> _logger;

    private const int BatchLimit = 100;
    private const int MaxAttemptsPerBatch = 5;
    private static readonly TimeSpan[] RetryBackoff =
    {
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(60),
        TimeSpan.FromHours(4),
        TimeSpan.FromHours(12)
    };

    public DigestFlushJob(
        SailboatNexusContext context,
        IChannelConfigResolver configResolver,
        IEnumerable<INotificationChannelAdapter> adapters,
        ILogger<DigestFlushJob> logger)
    {
        _context = context;
        _configResolver = configResolver;
        _adapters = adapters;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("alerts")]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var due = await _context.DigestBatches
            .Where(b => b.Status == DigestStatus.Open && b.FlushAt <= now)
            .OrderBy(b => b.FlushAt)
            .Take(BatchLimit)
            .ToListAsync(cancellationToken);

        if (due.Count == 0) return;

        var adapterByChannel = _adapters.ToDictionary(a => a.Channel);
        var flushed = 0;

        foreach (var batch in due)
        {
            if (cancellationToken.IsCancellationRequested) break;

            try
            {
                await FlushOneBatchAsync(batch, adapterByChannel, cancellationToken);
                flushed++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DigestFlushJob failed to flush batch {BatchId}", batch.Id);
                batch.AttemptCount++;
                if (batch.AttemptCount >= MaxAttemptsPerBatch)
                {
                    batch.Status = DigestStatus.Failed;
                }
                else
                {
                    var backoff = RetryBackoff[Math.Min(batch.AttemptCount - 1, RetryBackoff.Length - 1)];
                    batch.FlushAt = DateTime.UtcNow + backoff;
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        _configResolver.ClearCache();

        if (flushed > 0)
        {
            _logger.LogInformation("DigestFlushJob flushed {Count}/{Total} batches", flushed, due.Count);
        }
    }

    private async Task FlushOneBatchAsync(
        DigestBatch batch,
        IReadOnlyDictionary<DeliveryChannel, INotificationChannelAdapter> adapterByChannel,
        CancellationToken cancellationToken)
    {
        // Load the deliveries attached to this batch and the matching events.
        var deliveries = await _context.NotificationDeliveries
            .Where(d => d.DigestBatchId == batch.Id)
            .ToListAsync(cancellationToken);

        if (deliveries.Count == 0)
        {
            // Empty digest window — nothing attached. Close it out.
            batch.Status = DigestStatus.Closed;
            batch.SentAt = DateTime.UtcNow;
            return;
        }

        var eventIds = deliveries.Select(d => d.NotificationEventId).Distinct().ToList();
        var events = await _context.NotificationEvents
            .Where(e => eventIds.Contains(e.Id))
            .OrderByDescending(e => e.Severity)
            .ThenBy(e => e.CreatedAt)
            .ToListAsync(cancellationToken);

        if (events.Count == 0)
        {
            batch.Status = DigestStatus.Closed;
            batch.SentAt = DateTime.UtcNow;
            return;
        }

        if (!adapterByChannel.TryGetValue(batch.Channel, out var adapter))
        {
            _logger.LogError("No adapter registered for digest channel {Channel} (batch {BatchId})",
                batch.Channel, batch.Id);
            batch.Status = DigestStatus.Failed;
            foreach (var d in deliveries)
            {
                d.Status = DeliveryStatus.Failed;
                d.LastError = $"no_adapter_for_channel_{batch.Channel}";
            }
            return;
        }

        var cfg = await _configResolver.GetAsync(batch.UserId, cancellationToken);
        if (cfg is null)
        {
            _logger.LogWarning("DigestFlushJob could not resolve config for user {UserId}", batch.UserId);
            batch.Status = DigestStatus.Failed;
            foreach (var d in deliveries)
            {
                d.Status = DeliveryStatus.Failed;
                d.LastError = "user_config_unresolved";
            }
            return;
        }

        batch.AttemptCount++;
        ChannelSendResult result;
        try
        {
            result = await adapter.SendDigestAsync(batch, events, cfg, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Adapter {Channel} digest send threw for batch {BatchId}",
                batch.Channel, batch.Id);
            result = ChannelSendResult.TransientFailure($"adapter_exception: {ex.Message}");
        }

        if (result.Success)
        {
            batch.Status = DigestStatus.Sent;
            batch.SentAt = DateTime.UtcNow;
            foreach (var d in deliveries)
            {
                d.Status = DeliveryStatus.Sent;
                d.SentAt = DateTime.UtcNow;
                d.ProviderMessageId = result.ProviderMessageId;
                d.SkipReason = result.SkipReason;
                d.LastError = null;
            }
        }
        else if (result.ErrorCode == "PERMANENT")
        {
            batch.Status = DigestStatus.Failed;
            foreach (var d in deliveries)
            {
                d.Status = DeliveryStatus.Failed;
                d.LastError = result.ErrorMessage;
            }
        }
        else
        {
            // Transient — reschedule the batch. Deliveries stay Batched.
            if (batch.AttemptCount >= MaxAttemptsPerBatch)
            {
                batch.Status = DigestStatus.Failed;
                foreach (var d in deliveries)
                {
                    d.Status = DeliveryStatus.Failed;
                    d.LastError = $"max_attempts_exhausted: {result.ErrorMessage}";
                }
            }
            else
            {
                var backoff = RetryBackoff[Math.Min(batch.AttemptCount - 1, RetryBackoff.Length - 1)];
                batch.FlushAt = DateTime.UtcNow + backoff;
                foreach (var d in deliveries)
                {
                    d.LastError = result.ErrorMessage;
                }
            }
        }
    }
}
