using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas;

/// <summary>
/// Concrete broadcaster — wraps the <see cref="NotificationHub"/>
/// per-user group, mirroring <c>JourneyLiveBroadcaster</c>.
/// Failures are logged but never thrown, per the same contract as
/// other broadcasters in the codebase.
/// </summary>
public class AtlasLiveBroadcaster : IAtlasLiveBroadcaster
{
    private readonly IHubContext<NotificationHub> _notificationHub;
    private readonly ILogger<AtlasLiveBroadcaster> _logger;

    public AtlasLiveBroadcaster(
        IHubContext<NotificationHub> notificationHub,
        ILogger<AtlasLiveBroadcaster> logger)
    {
        _notificationHub = notificationHub;
        _logger = logger;
    }

    private static string GroupName(string aspNetUserId) => $"User_{aspNetUserId}";

    public Task BroadcastEntryReadAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.CodexEntryRead, new
        {
            codexEntryId,
            entrySlug,
            entryTitle,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastEntryMasteredAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int quizScorePct,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.CodexEntryMastered, new
        {
            codexEntryId,
            entrySlug,
            entryTitle,
            quizScorePct,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastGlossaryTermLearnedAsync(
        string aspNetUserId,
        int glossaryTermId,
        string term,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.GlossaryTermLearned, new
        {
            glossaryTermId,
            term,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastLabCompletedAsync(
        string aspNetUserId,
        int labId,
        string labSlug,
        string labTitle,
        int scorePct,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.InteractiveLabCompleted, new
        {
            labId,
            labSlug,
            labTitle,
            scorePct,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastRankAdvancedAsync(
        string aspNetUserId,
        AtlasRank newRank,
        string newRankName,
        int xpTotal,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.RankAdvanced, new
        {
            newRank,
            newRankName,
            xpTotal,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastXpAwardedAsync(
        string aspNetUserId,
        int xpAwarded,
        int newXpTotal,
        string reason,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.XpAwarded, new
        {
            xpAwarded,
            newXpTotal,
            reason,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastLabMasteredAsync(
        string aspNetUserId,
        int labId,
        string labSlug,
        string labTitle,
        int scorePct,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.InteractiveLabMastered, new
        {
            labId,
            labSlug,
            labTitle,
            scorePct,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastQuizPassedAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int scorePct,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.QuizPassed, new
        {
            codexEntryId,
            entrySlug,
            entryTitle,
            scorePct,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastQuizPerfectScoredAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.QuizPerfectScored, new
        {
            codexEntryId,
            entrySlug,
            entryTitle,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastPortDockedAsync(
        string aspNetUserId,
        int portId,
        string portName,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.HistoricalPortDocked, new
        {
            portId,
            portName,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastVoyageExploredAsync(
        string aspNetUserId,
        int voyageId,
        string voyageTitle,
        int xpAwarded,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.FamousVoyageExplored, new
        {
            voyageId,
            voyageTitle,
            xpAwarded,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    public Task BroadcastStreakUpdatedAsync(
        string aspNetUserId,
        int streakDays,
        int longestStreak,
        CancellationToken ct = default)
    {
        return SendAsync(aspNetUserId, SignalRMethods.Atlas.StreakUpdated, new
        {
            streakDays,
            longestStreak,
            timestamp = DateTime.UtcNow,
        }, ct);
    }

    private async Task SendAsync(
        string aspNetUserId,
        string methodName,
        object payload,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(aspNetUserId)) return;

        try
        {
            await _notificationHub.Clients
                .Group(GroupName(aspNetUserId))
                .SendAsync(methodName, payload, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to broadcast atlas event {Method} to user {UserId}",
                methodName, aspNetUserId);
        }
    }
}
