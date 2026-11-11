namespace SailNexus.Models.Notifications;

/// <summary>
/// Lifecycle state of a <see cref="DigestBatch"/> row.
/// <see cref="Closed"/> means the batch window expired without any events attaching.
/// </summary>
public enum DigestStatus : byte
{
    Open = 0,
    Sent = 1,
    Failed = 2,
    Closed = 3
}
