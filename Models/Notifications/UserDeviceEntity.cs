namespace SailNexus.Models.Notifications;

public class UserDeviceEntity
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public string DeviceType { get; set; } = ""; // iOS, Android, Web
    public string DeviceToken { get; set; } = "";
    public string FcmToken { get; set; } = "";
    public string DeviceId { get; set; } = "";
    public string? DeviceName { get; set; }
    public string? Platform { get; set; }
    public string? AppVersion { get; set; }
    public string? OsVersion { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime LastSeen { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
