using System;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;

namespace SailNexus.Models.Notifications;

/// <summary>
/// A single fired alert. Append-only at the row level — only state bits
/// (ReadAt / DismissedAt / PinnedAt) are updated post-insert. This IS the
/// inbox source of truth: the bell dropdown and <c>/app/inbox</c> page both
/// query this table.
///
/// Replaces <c>PriceAlertHistory</c> (historical triggers) and the legacy
/// <c>Notification</c> bell table (server-pushed events) — one shared stream.
/// </summary>
public class NotificationEvent
{
    public long Id { get; set; }

    public int UserId { get; set; }

    /// <summary>
    /// The subscription that produced this event. Nullable so digest rollups
    /// and historical backfill rows (where the source subscription was
    /// deleted) can still appear in the inbox as "Archived alert".
    /// </summary>
    public int? AlertSubscriptionId { get; set; }

    /// <summary>
    /// Denormalized from the subscription for query speed — the inbox feed
    /// filters by Kind without joining.
    /// </summary>
    public AlertSubscriptionKind Kind { get; set; }

    public NotificationSeverity Severity { get; set; }

    /// <summary>
    /// Domain event type that produced this notification. Denormalized for
    /// query speed and to survive event-log archival.
    /// </summary>
    public CatalogEventType TriggerEventType { get; set; }

    /// <summary>
    /// FK into <see cref="CatalogDomainEvent.Id"/>. Nullable because
    /// digest-rollup events aren't tied to one source event.
    /// </summary>
    public long? CatalogDomainEventId { get; set; }

    /// <summary>
    /// Primary boat the event is "about". Nullable for market events.
    /// </summary>
    public int? PrimaryBoatListingId { get; set; }

    /// <summary>
    /// JSON array of boat IDs for multi-match events (e.g., a
    /// SavedSearchWatch that matched 5 new listings in one pass).
    /// </summary>
    public string? MatchedBoatIdsJson { get; set; }

    public int MatchCount { get; set; } = 1;

    /// <summary>
    /// Similarity / deal score, when applicable. Null for price-drop or
    /// listing-status events.
    /// </summary>
    public decimal? MatchScore { get; set; }

    /// <summary>
    /// Deduplication key: <c>SHA256(SubscriptionId + '|' + CatalogDomainEventId + '|' + PrimaryBoatListingId)</c>.
    /// Enforced unique per (AlertSubscriptionId, DedupKey). Re-processing the
    /// same event hits the unique constraint and is silently skipped by the
    /// matcher — handles outbox redelivery and crash recovery.
    /// </summary>
    public string DedupKey { get; set; } = "";

    /// <summary>
    /// Rendered title, computed at match time. Up to 200 chars.
    /// Example: "Catalina 42 dropped $4,500".
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Rendered body copy, up to 2000 chars.
    /// </summary>
    public string Body { get; set; } = "";

    /// <summary>
    /// Denormalized render-ready context (boat info, price deltas, match
    /// reasons, action URL). Shape varies by Kind/EventType. Denormalized so
    /// the inbox feed doesn't need to join to <c>BoatListings</c> per row.
    /// </summary>
    public string PayloadJson { get; set; } = "{}";

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Set when the user reads this notification. Drives the bell-badge
    /// unread count and the inbox filter.
    /// </summary>
    public DateTime? ReadAt { get; set; }

    /// <summary>
    /// Set when the user dismisses (swipes away) this notification.
    /// Dismissed events are hidden from the default inbox feed but remain in
    /// the database for forensic and undo purposes.
    /// </summary>
    public DateTime? DismissedAt { get; set; }

    /// <summary>
    /// Set when the user pins this notification to keep it around.
    /// Pinned notifications resist dismissal and appear at the top of the feed.
    /// </summary>
    public DateTime? PinnedAt { get; set; }

    /// <summary>
    /// When a digest rollup bundles this notification, this points at the
    /// parent rollup <see cref="NotificationEvent"/>. The parent has
    /// <c>TriggerEventType = DigestRollup</c> (or Kind-specific equivalent).
    /// </summary>
    public long? RolledUpIntoId { get; set; }

    /// <summary>
    /// Backfill source tracking. Non-null when this row was created by the
    /// Phase E job from a <c>PriceAlertHistory</c> row.
    /// </summary>
    public long? MigratedFromPriceAlertHistoryId { get; set; }

    /// <summary>
    /// Backfill source tracking. Non-null when this row was created by the
    /// Phase E job from a legacy <c>Notification</c> (bell) row.
    /// </summary>
    public int? MigratedFromNotificationId { get; set; }
}
