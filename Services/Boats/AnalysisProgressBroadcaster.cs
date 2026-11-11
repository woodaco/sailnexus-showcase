using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.Hubs;

namespace SailNexus.Services.Boats;

/// <summary>
/// Pushes per-listing AI analysis lifecycle events to the user's
/// NotificationHub group (<c>User_{aspNetUserId}</c>). Mirrors the pattern
/// used by JourneyLiveBroadcaster — failures are logged and swallowed so a
/// missed real-time delivery never aborts an analysis run.
/// </summary>
public class AnalysisProgressBroadcaster : IAnalysisProgressBroadcaster
{
    private readonly IHubContext<NotificationHub> _hub;
    private readonly ILogger<AnalysisProgressBroadcaster> _logger;

    public AnalysisProgressBroadcaster(
        IHubContext<NotificationHub> hub,
        ILogger<AnalysisProgressBroadcaster> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task BroadcastStartedAsync(string? aspNetUserId, int boatId, AnalysisReason reason, CancellationToken ct = default)
        => SendAsync(aspNetUserId, SignalRMethods.AIAnalysis.AnalysisStarted,
            new AnalysisStartedEvent(boatId, reason, DateTime.UtcNow), ct);

    public Task BroadcastComponentStartedAsync(string? aspNetUserId, int boatId, AnalysisComponent component, CancellationToken ct = default)
        => SendAsync(aspNetUserId, SignalRMethods.AIAnalysis.ComponentStarted,
            new AnalysisComponentStartedEvent(boatId, component, DateTime.UtcNow), ct);

    public Task BroadcastComponentCompletedAsync(string? aspNetUserId, int boatId, AnalysisComponent component, object? result, CancellationToken ct = default)
        => SendAsync(aspNetUserId, SignalRMethods.AIAnalysis.ComponentCompleted,
            new AnalysisComponentCompletedEvent(boatId, component, DateTime.UtcNow, result), ct);

    public Task BroadcastComponentFailedAsync(string? aspNetUserId, int boatId, AnalysisComponent component, string errorMessage, CancellationToken ct = default)
        => SendAsync(aspNetUserId, SignalRMethods.AIAnalysis.ComponentFailed,
            new AnalysisComponentFailedEvent(boatId, component, DateTime.UtcNow, errorMessage), ct);

    public Task BroadcastCompletedAsync(string? aspNetUserId, int boatId, AnalysisStatus finalStatus, CancellationToken ct = default)
        => SendAsync(aspNetUserId, SignalRMethods.AIAnalysis.AnalysisCompleted,
            new AnalysisCompletedEvent(boatId, finalStatus, DateTime.UtcNow), ct);

    private async Task SendAsync(string? aspNetUserId, string method, object payload, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(aspNetUserId)) return;

        try
        {
            await _hub.Clients
                .Group($"User_{aspNetUserId}")
                .SendAsync(method, payload, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast {Method} payload to user {UserId}",
                method, aspNetUserId);
        }
    }
}
