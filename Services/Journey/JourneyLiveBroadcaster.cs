using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Journey;
using SailNexus.Hubs;

namespace SailNexus.Services.Journey;

/// <summary>
/// SignalR broadcaster for live voyage updates. Sends to the
/// <c>User_{AspNetUserId}</c> group on the existing NotificationHub so no new
/// hub or client connection is required.
///
/// Failures are swallowed (but logged) — a missed real-time delivery must
/// never fail the caller's write path.
/// </summary>
public class JourneyLiveBroadcaster : IJourneyLiveBroadcaster
{
    private readonly IHubContext<NotificationHub> _notificationHub;
    private readonly IJourneyEventCache _eventCache;
    private readonly ILogger<JourneyLiveBroadcaster> _logger;

    public JourneyLiveBroadcaster(
        IHubContext<NotificationHub> notificationHub,
        IJourneyEventCache eventCache,
        ILogger<JourneyLiveBroadcaster> logger)
    {
        _notificationHub = notificationHub;
        _eventCache = eventCache;
        _logger = logger;
    }

    public async Task BroadcastEventAsync(string aspNetUserId, JourneyEvent evt, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId) || evt is null) return;

        try
        {
            // Ensure visual metadata is populated before the client gets it.
            JourneyEventMetadata.Apply(evt);

            // W8-5: invalidate the cached collector result so the next read
            // path (summary, milestones, insights) sees the new event.
            _eventCache.InvalidateUser(aspNetUserId);

            await _notificationHub.Clients
                .Group($"User_{aspNetUserId}")
                .SendAsync(SignalRMethods.Journey.JourneyEventReceived, evt, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast journey event {EventId} to user {UserId}",
                evt.Id, aspNetUserId);
        }
    }

    public async Task BroadcastMilestoneAsync(string aspNetUserId, JourneyMilestone milestone, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId) || milestone is null) return;

        try
        {
            _eventCache.InvalidateUser(aspNetUserId);

            await _notificationHub.Clients
                .Group($"User_{aspNetUserId}")
                .SendAsync(SignalRMethods.Journey.MilestoneUnlocked, milestone, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast milestone {Code} to user {UserId}",
                milestone.Code, aspNetUserId);
        }
    }

    public async Task BroadcastStageAdvancedAsync(string aspNetUserId, JourneyStage stage, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(aspNetUserId) || stage is null) return;

        try
        {
            _eventCache.InvalidateUser(aspNetUserId);

            await _notificationHub.Clients
                .Group($"User_{aspNetUserId}")
                .SendAsync(SignalRMethods.Journey.StageAdvanced, stage, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast stage advance {Code} to user {UserId}",
                stage.Code, aspNetUserId);
        }
    }
}
