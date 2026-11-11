namespace SailNexus.Services.Atlas;

/// <summary>
/// Real-time SignalR fan-out for atlas activity. Reuses the
/// <c>NotificationHub</c> per-user group pattern
/// (<c>User_{AspNetUserId}</c>) that the Journey subsystem already
/// uses, so no new hub or client connection is required.
///
/// Every method is fire-and-forget from the caller's perspective —
/// failures are logged but swallowed so the write path is never
/// blocked by a missing SignalR connection.
/// </summary>
public interface IAtlasLiveBroadcaster
{
    /// <summary>Fires when the user finishes reading a codex entry.</summary>
    Task BroadcastEntryReadAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int xpAwarded,
        CancellationToken ct = default);

    /// <summary>Fires when a user passes a quiz at the mastery threshold.</summary>
    Task BroadcastEntryMasteredAsync(
        string aspNetUserId,
        int codexEntryId,
        string entrySlug,
        string entryTitle,
        int quizScorePct,
        int xpAwarded,
        CancellationToken ct = default);

    /// <summary>Fires on first-hover "I read this" of a glossary term.</summary>
    Task BroadcastGlossaryTermLearnedAsync(
        string aspNetUserId,
        int glossaryTermId,
        string term,
        int xpAwarded,
        CancellationToken ct = default);

    /// <summary>Fires when the user completes an interactive lab.</summary>
    Task BroadcastLabCompletedAsync(
        string aspNetUserId,
        int labId,
        string labSlug,
        string labTitle,
        int scorePct,
        int xpAwarded,
        CancellationToken ct = default);

    /// <summary>Fires when the user's atlas rank advances.</summary>
    Task BroadcastRankAdvancedAsync(
        string aspNetUserId,
        Models.Atlas.AtlasRank newRank,
        string newRankName,
        int xpTotal,
        CancellationToken ct = default);

    /// <summary>Fires on any XP award for the XP-bar animation.</summary>
    Task BroadcastXpAwardedAsync(
        string aspNetUserId,
        int xpAwarded,
        int newXpTotal,
        string reason,
        CancellationToken ct = default);

    /// <summary>Fires when a user masters an interactive lab (score >= 90%).</summary>
    Task BroadcastLabMasteredAsync(
        string aspNetUserId, int labId, string labSlug, string labTitle,
        int scorePct, int xpAwarded, CancellationToken ct = default);

    /// <summary>Fires when a user passes a quiz (any passing score).</summary>
    Task BroadcastQuizPassedAsync(
        string aspNetUserId, int codexEntryId, string entrySlug,
        string entryTitle, int scorePct, int xpAwarded, CancellationToken ct = default);

    /// <summary>Fires when a user achieves a perfect quiz score.</summary>
    Task BroadcastQuizPerfectScoredAsync(
        string aspNetUserId, int codexEntryId, string entrySlug,
        string entryTitle, int xpAwarded, CancellationToken ct = default);

    /// <summary>Fires when the user docks at a historical port for the first time.</summary>
    Task BroadcastPortDockedAsync(
        string aspNetUserId, int portId, string portName,
        int xpAwarded, CancellationToken ct = default);

    /// <summary>Fires when the user explores a famous voyage for the first time.</summary>
    Task BroadcastVoyageExploredAsync(
        string aspNetUserId, int voyageId, string voyageTitle,
        int xpAwarded, CancellationToken ct = default);

    /// <summary>Fires when the user's activity streak updates.</summary>
    Task BroadcastStreakUpdatedAsync(
        string aspNetUserId, int streakDays, int longestStreak,
        CancellationToken ct = default);
}
