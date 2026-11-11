using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Persists per-admin dismiss / accept / created-rule actions for the
/// recommendation + insight cards surfaced by the providers. Sole writer
/// of <see cref="AdaptiveLearningInsightDismissal"/> rows. The generators
/// (read-only) consume <see cref="GetDismissedIdsAsync"/> to filter cards
/// out for the requesting admin.
/// </summary>
public interface IAdaptiveLearningInsightDismissalRepository
{
    /// <summary>
    /// Upsert a dismissal/acceptance row. If a row already exists for
    /// <c>(aspNetUserId, insightId, action)</c>, refreshes
    /// <c>DismissedAt</c> + <c>Notes</c> + <c>DismissalCategory</c> +
    /// <c>ExpiresAt</c> in place rather than creating a duplicate.
    ///
    /// For <see cref="LearningInsightAction.Dismissed"/>, the caller is
    /// expected to pass <paramref name="expiresAt"/> = now +
    /// <c>AdaptiveLearningConfiguration.DismissalTtlDays</c>. For
    /// <see cref="LearningInsightAction.Accepted"/> /
    /// <see cref="LearningInsightAction.CreatedRule"/>, pass <c>null</c>
    /// (permanent suppression).
    /// </summary>
    Task<AdaptiveLearningInsightDismissal> RecordAsync(
        string insightId,
        LearningInsightKind kind,
        LearningInsightAction action,
        string aspNetUserId,
        string? email,
        LearningInsightDismissalCategory category,
        string? notes,
        int? relatedRuleId,
        DateTime? expiresAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the stable insight ids the given admin has currently
    /// suppressed (Dismissed-and-not-yet-expired, or Accepted, or
    /// CreatedRule). The generators short-circuit cards whose id is in
    /// this set.
    /// </summary>
    Task<HashSet<string>> GetDismissedIdsAsync(
        string aspNetUserId,
        LearningInsightKind kind,
        DateTime nowUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Hard-delete rows whose <c>ExpiresAt &lt; nowUtc</c>. Run by the
    /// daily Hangfire cleanup job so the table doesn't grow forever.
    /// Returns the count of rows removed.
    /// </summary>
    Task<int> CleanupExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}
