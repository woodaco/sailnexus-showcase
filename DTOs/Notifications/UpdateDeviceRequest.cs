namespace SailNexus.DTOs.Notifications;

public class UpdateDeviceRequest
{
    public string? DeviceToken { get; set; }
    public string? Platform { get; set; }
    public string? DeviceName { get; set; }
    public string? AppVersion { get; set; }
    public string? OsVersion { get; set; }
    public string? DeviceType { get; set; }
    public string? DeviceId { get; set; }
    public bool? IsActive { get; set; }
}