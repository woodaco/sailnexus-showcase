namespace SailNexus.Models.Notifications;

/// <summary>
/// Channel a <see cref="NotificationDelivery"/> row is scheduled to deliver on.
/// Matches the key on <c>INotificationChannelAdapter</c>.
/// </summary>
public enum DeliveryChannel : byte
{
    Inbox = 1,
    Email = 2,
    Push = 3,
    Sms = 4
}
