using SailNexus.DTOs.Journey;

namespace SailNexus.Services.Journey;

/// <summary>
/// Broadcasts newly-created journey events to the user's SignalR group so the
/// Voyage tab can splash a new waypoint onto the globe in real time. Reuses
/// <c>NotificationHub</c>'s per-user group (<c>User_{AspNetUserId}</c>) rather
/// than adding a new hub.
///
/// Extension points (to be called from write services as events happen):
///   - BroadcastEventAsync — generic path; callers pre-build a JourneyEvent
///   - BroadcastMilestoneAsync — for newly unlocked commendations
///   - BroadcastStageAdvancedAsync — for stage transitions
/// </summary>
public interface IJourneyLiveBroadcaster
{
    Task BroadcastEventAsync(string aspNetUserId, JourneyEvent evt, CancellationToken ct = default);
    Task BroadcastMilestoneAsync(string aspNetUserId, JourneyMilestone milestone, CancellationToken ct = default);
    Task BroadcastStageAdvancedAsync(string aspNetUserId, JourneyStage stage, CancellationToken ct = default);
}
