using System;

namespace SailNexus.Models.Notifications;

/// <summary>
/// One row per channel × <see cref="NotificationEvent"/>. Tracks the lifecycle
/// of a single delivery attempt to one user on one channel. The dispatcher
/// scans for Pending rows and fans out to the appropriate channel adapter.
///
/// Feeds the "why didn't I get an email" debugger — operators can see every
/// send attempt, skip reason, provider message ID, and retry count.
/// </summary>
public class NotificationDelivery
{
    public long Id { get; set; }

    public long NotificationEventId { get; set; }

    public DeliveryChannel Channel { get; set; }

    public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;

    /// <summary>
    /// When a delivery is suppressed/skipped, the reason tag. Examples:
    /// <c>"quiet_hours"</c>, <c>"preferences_off"</c>, <c>"rate_limited"</c>,
    /// <c>"no_phone"</c>, <c>"severity_below_threshold"</c>, <c>"no_active_devices"</c>.
    /// Suppressed deliveries still get a row so operators can audit why nothing
    /// was sent.
    /// </summary>
    public string? SkipReason { get; set; }

    public int AttemptCount { get; set; }

    public DateTime? FirstAttemptAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }

    /// <summary>
    /// When the next retry should be attempted. The dispatcher only picks up
    /// rows where <c>NextAttemptAt &lt;= UTCNOW</c>. Exponential backoff schedule
    /// <c>[30s, 2m, 10m, 1h, 6h]</c>.
    /// </summary>
    public DateTime? NextAttemptAt { get; set; }

    public DateTime? SentAt { get; set; }

    /// <summary>
    /// Last error message when a delivery failed. Cleared on success.
    /// </summary>
    public string? LastError { get; set; }

    /// <summary>
    /// Provider-assigned identifier for traceability. SendGrid message ID,
    /// Twilio SID, FCM message ID, etc.
    /// </summary>
    public string? ProviderMessageId { get; set; }

    /// <summary>
    /// When non-null, this delivery is attached to an open <see cref="DigestBatch"/>
    /// and will be flushed by the digest job, not the instant dispatcher.
    /// </summary>
    public long? DigestBatchId { get; set; }

    /// <summary>
    /// Navigation property to the parent digest batch. Used so EF can resolve
    /// the FK when a new batch + new delivery are saved in the same transaction
    /// (the dispatcher's materialization step creates both together).
    /// </summary>
    public DigestBatch? DigestBatch { get; set; }
}
