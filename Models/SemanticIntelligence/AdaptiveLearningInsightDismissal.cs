using SailNexus.Models.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Per-admin dismissal/acceptance record for a single recommendation or
/// insight card surfaced by the providers. Stores only the stable
/// <see cref="InsightId"/> + action — never the body. Bodies are
/// regenerated fresh on every <c>GET /learning/recommendations</c> or
/// <c>GET /learning/insights</c> call so they can't go stale.
///
/// Lifecycle:
/// <list type="bullet">
///   <item><see cref="LearningInsightAction.Dismissed"/> rows get
///         <see cref="ExpiresAt"/> = now + <c>DismissalTtlDays</c> config.
///         Cleanup job removes expired rows so the table doesn't grow.</item>
///   <item><see cref="LearningInsightAction.Accepted"/> +
///         <see cref="LearningInsightAction.CreatedRule"/> rows have
///         <c>ExpiresAt = null</c> — permanent suppression.</item>
/// </list>
///
/// UNIQUE <c>(DismissedByAspNetUserId, InsightId, Action)</c> so the same
/// admin can't double-dismiss the same id; re-dismiss is an upsert.
/// </summary>
public class AdaptiveLearningInsightDismissal
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Stable, deterministic id of the underlying signal. Matches the
    /// id emitted by the corresponding <c>IRecommendationProvider</c> or
    /// <c>IInsightProvider</c> (e.g. <c>"rec:underperforming-rule:5:42"</c>,
    /// <c>"insight:domain-quality:yachtworld.com"</c>). The provider's
    /// id template is the source of truth — never invent ids elsewhere.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string InsightId { get; set; } = string.Empty;

    /// <summary>Distinguishes a recommendation from an insight.</summary>
    public LearningInsightKind Kind { get; set; }

    /// <summary>What the admin did (dismiss / accept / create rule).</summary>
    public LearningInsightAction Action { get; set; }

    /// <summary>
    /// Free-text or enum-coded reason the admin gave. Required surface
    /// per <see cref="LearningInsightAction.Dismissed"/>; optional for
    /// <see cref="LearningInsightAction.Accepted"/> / <see cref="LearningInsightAction.CreatedRule"/>.
    /// </summary>
    public LearningInsightDismissalCategory DismissalCategory { get; set; }
        = LearningInsightDismissalCategory.Unspecified;

    /// <summary>
    /// AspNet user id of the admin who took the action. Per-admin scoping:
    /// admin A's dismissal does NOT hide the card from admin B (decision
    /// captured in plan questions).
    /// </summary>
    [Required]
    [MaxLength(450)]
    public string DismissedByAspNetUserId { get; set; } = string.Empty;

    /// <summary>
    /// Snapshot of the admin's email at action time. Redundant with the
    /// FK but useful for the admin display so the UI doesn't have to join
    /// against the identity context.
    /// </summary>
    [MaxLength(256)]
    public string? DismissedByEmail { get; set; }

    public DateTime DismissedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Free-text notes from the "Why dismiss?" modal.</summary>
    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Optional FK to a rule the action concerned. Set for
    /// <see cref="LearningInsightAction.CreatedRule"/> so the outcomes
    /// page can join straight to the materialized rule; nullable otherwise.
    /// </summary>
    public int? RelatedRuleId { get; set; }
    [ForeignKey(nameof(RelatedRuleId))]
    public virtual AdaptiveLearningRule? RelatedRule { get; set; }

    /// <summary>
    /// When the row should be considered expired (and removed by the
    /// cleanup job). <c>null</c> = permanent.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }
}
