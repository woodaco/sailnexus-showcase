namespace SailNexus.Models.Notifications;

/// <summary>
/// Lifecycle state of a <see cref="NotificationDelivery"/> row.
/// Dispatcher scans for <see cref="Pending"/> rows with elapsed NextAttemptAt.
/// <see cref="Batched"/> rows are attached to an open <see cref="DigestBatch"/>
/// and are flushed by the digest job, not the instant dispatcher.
/// </summary>
public enum DeliveryStatus : byte
{
    Pending = 0,
    Sent = 1,
    Failed = 2,
    Suppressed = 3,
    Batched = 4
}
