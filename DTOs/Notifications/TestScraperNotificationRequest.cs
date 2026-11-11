namespace SailNexus.DTOs.Notifications;

public class TestScraperNotificationRequest
{
    public NotificationChannel Channel { get; set; }
    public string Recipient { get; set; } = string.Empty;
}