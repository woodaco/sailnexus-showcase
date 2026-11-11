using System;

namespace SailNexus.Models.Alerts;

/// <summary>
/// Append-only audit trail of <see cref="AlertSubscription"/> lifecycle events.
/// Used when a user asks "why did my alert stop firing" — we can show them
/// exactly what changed and when.
/// </summary>
public class AlertSubscriptionAudit
{
    public long Id { get; set; }

    public int AlertSubscriptionId { get; set; }

    public DateTime ChangedAt { get; set; }

    /// <summary>
    /// User who made the change. Null if the change was automatic
    /// (e.g., auto-deactivated after Pro subscription lapsed).
    /// </summary>
    public int? ChangedBy { get; set; }

    /// <summary>
    /// Categorical change type. One of: <c>"created"</c>, <c>"edited"</c>,
    /// <c>"paused"</c>, <c>"resumed"</c>, <c>"deleted"</c>, <c>"restored"</c>,
    /// <c>"auto_deactivated"</c>, <c>"merged"</c>.
    /// </summary>
    public string ChangeType { get; set; } = "";

    /// <summary>
    /// Serialized subscription state before the change. Null for <c>"created"</c>.
    /// </summary>
    public string? BeforeJson { get; set; }

    /// <summary>
    /// Serialized subscription state after the change. Null for <c>"deleted"</c>.
    /// </summary>
    public string? AfterJson { get; set; }

    /// <summary>
    /// Human-readable reason for the change, if applicable. E.g., for
    /// auto-deactivations: <c>"pro_subscription_lapsed"</c>. For merges:
    /// <c>"dedup-collision-with-sub-42"</c>.
    /// </summary>
    public string? Reason { get; set; }
}
