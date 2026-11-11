using System;

namespace SailNexus.Models.Notifications;

/// <summary>
/// Groups multiple <see cref="NotificationDelivery"/> rows into a single
/// roll-up notification flushed at a scheduled time. Used for hourly, daily,
/// and weekly digests, plus the quiet-hours-hold pseudo-frequency.
/// </summary>
public class DigestBatch
{
    public long Id { get; set; }

    public int UserId { get; set; }

    public DeliveryChannel Channel { get; set; }

    public DigestFrequency Frequency { get; set; }

    public DateTime OpenedAt { get; set; }

    /// <summary>
    /// When the batch is scheduled to flush. Computed in the user's local
    /// timezone and stored as UTC. The digest flush job picks up batches
    /// where <c>Status = Open AND FlushAt &lt;= UTCNOW</c>.
    /// </summary>
    public DateTime FlushAt { get; set; }

    public DigestStatus Status { get; set; } = DigestStatus.Open;

    public int EventCount { get; set; }

    public int AttemptCount { get; set; }

    public DateTime? SentAt { get; set; }
}
