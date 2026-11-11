namespace SailNexus.DTOs.Notifications;

public class NotificationActionDto
{
    public NotificationChannel Channel { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string? Template { get; set; }
    public Dictionary<string, object> Parameters { get; set; } = new();
}