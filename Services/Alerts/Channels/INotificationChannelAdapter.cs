using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Per-channel delivery adapter. One implementation per
/// <see cref="DeliveryChannel"/>. Resolved by the
/// <see cref="NotificationDispatcherBackgroundService"/> via keyed lookup on
/// <see cref="Channel"/>.
///
/// Adapters are stateless beyond their injected dependencies and are safe to
/// call concurrently from the dispatcher host (which uses a per-channel
/// <c>SemaphoreSlim</c> for rate control).
/// </summary>
public interface INotificationChannelAdapter
{
    DeliveryChannel Channel { get; }

    Task<ChannelSendResult> SendAsync(
        NotificationEvent evt,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken);

    /// <summary>
    /// Send a digest rollup bundling multiple notification events into a
    /// single user-visible message. Called by <c>DigestFlushJob</c> when a
    /// <see cref="DigestBatch"/> reaches its flush window.
    ///
    /// Default implementation iterates events and calls <see cref="SendAsync"/>
    /// once per event — correct for channels that don't benefit from batching
    /// (inbox is already individually visible, SMS never digests). Channels
    /// that DO benefit (email, push) override with a single grouped send.
    /// </summary>
    async Task<ChannelSendResult> SendDigestAsync(
        DigestBatch batch,
        IReadOnlyList<NotificationEvent> events,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (events.Count == 0)
            return ChannelSendResult.SkippedEmpty;

        // Fallback path: per-event send.
        foreach (var evt in events)
        {
            var result = await SendAsync(evt, config, cancellationToken);
            if (!result.Success) return result;
        }
        return ChannelSendResult.SuccessWithNoProviderId;
    }
}
