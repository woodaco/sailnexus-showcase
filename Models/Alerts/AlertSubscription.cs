using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Alerts;

/// <summary>
/// Represents a single user subscription to a stream of notifications.
/// Polymorphic via <see cref="Kind"/>. The shape of <see cref="CriteriaJson"/>
/// is determined by the Kind and validated at write time by
/// <c>AlertSubscriptionValidator</c>.
///
/// Replaces the legacy <c>PriceAlert</c> union table. Referential integrity
/// to Kind-specific targets (boat listings, saved searches, clusters) lives
/// inside <see cref="CriteriaJson"/> and is enforced by the matcher, not by
/// FK columns — intentional, so a deleted target soft-disables subs instead
/// of destroying historical data.
/// </summary>
public class AlertSubscription
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>
    /// Discriminator determining the shape of <see cref="CriteriaJson"/>.
    /// </summary>
    public AlertSubscriptionKind Kind { get; set; }

    public string? Name { get; set; }

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Snooze expiry. When set and in the future, the matcher skips this
    /// subscription. Auto-resumes after the timestamp elapses.
    /// </summary>
    public DateTime? PausedUntil { get; set; }

    /// <summary>
    /// Computed at insert from <see cref="Kind"/>. True for Pro-only kinds
    /// (DealWatch, SimilarBoatWatch, MarketWatch). Cached here to simplify
    /// listing/filtering without recomputing the gate rules.
    /// </summary>
    public bool RequiresProTier { get; set; }

    /// <summary>
    /// Typed criteria payload, shape determined by <see cref="Kind"/>.
    /// Validated strictly on write. See <c>Models/Alerts/V2/Criteria/</c>.
    /// </summary>
    public string CriteriaJson { get; set; } = "";

    /// <summary>
    /// SHA-256 hash of <c>Kind + '|' + normalized CriteriaJson</c>. PERSISTED
    /// COMPUTED column at the database level (see AlertSubscriptionMap). Used
    /// to enforce the filtered unique index that prevents duplicate
    /// subscriptions with equivalent criteria.
    /// </summary>
    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    public string CriteriaHash { get; set; } = "";

    /// <summary>
    /// Per-subscription override of the user's notification preferences.
    /// Shape is a partial <c>PreferenceBlock</c> — null fields inherit from
    /// the per-Kind level, which inherits from the user's global level.
    /// </summary>
    public string? PreferencesOverrideJson { get; set; }

    /// <summary>
    /// Cached most-recent <see cref="NotificationEvent.CreatedAt"/>. Updated
    /// by the matcher when it generates an event. Used for sorting the
    /// management page by "most recently fired".
    /// </summary>
    public DateTime? LastMatchedAt { get; set; }

    /// <summary>
    /// Cached lifetime count of <see cref="NotificationEvent"/> rows this
    /// subscription has produced.
    /// </summary>
    public int MatchCount { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Soft delete marker. Query filter excludes rows with non-null DeletedAt
    /// from normal queries. The backfill uses non-null DeletedAt to migrate
    /// inactive legacy alerts without occupying the unique index.
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// Backfill source tracking. Non-null if this subscription was created
    /// by the Phase E migration job from a legacy <c>PriceAlert</c> row.
    /// Unique when not null — enforced by filtered index.
    /// </summary>
    public int? MigratedFromPriceAlertId { get; set; }

    /// <summary>
    /// Match-time status marker surfaced to the UI when a matcher cannot
    /// evaluate the subscription because a pre-requisite (e.g. a semantic
    /// cluster for a <see cref="Kind"/> = SimilarBoatWatch with a ClusterSeed)
    /// has not yet been computed. Known values:
    /// <list type="bullet">
    ///  <item><description><c>"seed-pending"</c> — cluster seed has not yet been computed</description></item>
    ///  <item><description><c>null</c> — no outstanding seed issue</description></item>
    /// </list>
    /// Frontend renders this as a "Seed pending" badge. Cleared back to null
    /// the next time the matcher successfully evaluates the subscription.
    /// </summary>
    public string? SeedStatus { get; set; }
}
