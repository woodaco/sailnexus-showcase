namespace SailNexus.Models.Notifications;

/// <summary>
/// Controls how the preference resolver treats a non-Urgent event fired inside
/// the user's configured quiet hours. <see cref="Suppress"/> drops email/push/SMS
/// entirely (inbox still fires). <see cref="HoldAndBatch"/> holds the delivery
/// and batches it into a pseudo-digest that flushes at the end of quiet hours.
/// </summary>
public enum QuietHoursBehavior : byte
{
    Suppress = 0,
    HoldAndBatch = 1
}
