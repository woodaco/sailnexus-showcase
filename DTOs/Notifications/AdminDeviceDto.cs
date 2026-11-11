namespace SailNexus.DTOs.Notifications;

public class AdminDeviceDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public string DeviceType { get; set; } = string.Empty;
    public string DeviceToken { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public string? Platform { get; set; }
    public bool IsActive { get; set; }
    public DateTime LastSeen { get; set; }
    public DateTime CreatedAt { get; set; }
    public int NotificationsSent { get; set; }
    public DateTime? LastNotificationSent { get; set; }
}