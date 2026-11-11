using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Inbox channel. The <see cref="NotificationEvent"/> is already persisted
/// (it IS the inbox row) — this adapter's job is to push a live SignalR
/// event so the bell dropdown's badge count ticks up in real time.
///
/// Sends the canonical <see cref="SignalRMethods.Notification.AlertEventReceived"/>
/// event. The legacy 6 SignalR events are preserved in parallel during the
/// 2-release deprecation window and are NOT fired here — old code paths
/// continue firing them until they're carved out in Phase H.
/// </summary>
public sealed class InboxChannelAdapter : INotificationChannelAdapter
{
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<InboxChannelAdapter> _logger;

    public InboxChannelAdapter(
        IHubContext<NotificationHub> hubContext,
        ILogger<InboxChannelAdapter> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public DeliveryChannel Channel => DeliveryChannel.Inbox;

    public async Task<ChannelSendResult> SendAsync(
        NotificationEvent evt,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(config.AspNetUserId))
        {
            // App-level User row exists but isn't linked to an ASP.NET Identity
            // user. Surface this loudly — silent skip used to hide orphaned
            // accounts indefinitely. ChannelConfigResolver also WARNs on first
            // miss per process; this catches per-event misses.
            _logger.LogWarning(
                "InboxChannelAdapter skipping User {UserId} — no AspNetUserId linkage (orphaned or Identity-deleted)",
                config.UserId);
            return ChannelSendResult.Skipped("no_aspnet_user_id");
        }

        var payload = new
        {
            id = evt.Id,
            subscriptionId = evt.AlertSubscriptionId,
            subscriptionKind = (byte)evt.Kind,
            triggerEventType = (byte)evt.TriggerEventType,
            severity = (byte)evt.Severity,
            title = evt.Title,
            body = evt.Body,
            primaryBoatListingId = evt.PrimaryBoatListingId,
            matchScore = evt.MatchScore,
            matchCount = evt.MatchCount,
            payload = evt.PayloadJson,
            createdAt = evt.CreatedAt
        };

        try
        {
            await _hubContext.Clients
                .Group($"User_{config.AspNetUserId}")
                .SendAsync(SignalRMethods.Notification.AlertEventReceived, payload, cancellationToken);
            return ChannelSendResult.Succeeded();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "InboxChannelAdapter SignalR invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"signalr_invalid_state: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }
}
