using Microsoft.AspNetCore.SignalR;
using SailNexus.DTOs.FeatureFlags;
using SailNexus.Hubs;

namespace SailNexus.Services.FeatureFlags;

/// <summary>
/// Fans feature-flag changes out to the existing AdminNotifications group on
/// <see cref="NotificationHub"/>. Admins automatically join that group on
/// connect (see Hubs/NotificationHub.cs OnConnectedAsync).
/// </summary>
public sealed class FeatureFlagBroadcaster
{
    public const string AdminGroup = "AdminNotifications";
    public const string EventName = "FeatureFlagChanged";

    private readonly IHubContext<NotificationHub> _hub;
    private readonly ILogger<FeatureFlagBroadcaster> _logger;

    public FeatureFlagBroadcaster(IHubContext<NotificationHub> hub, ILogger<FeatureFlagBroadcaster> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public async Task BroadcastChangedAsync(FeatureFlagSnapshot snapshot, CancellationToken ct)
    {
        try
        {
            await _hub.Clients.Group(AdminGroup).SendAsync(EventName, snapshot, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast FeatureFlagChanged for {Flag} — admins won't see live update",
                snapshot.Name);
        }
    }
}
