using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Notifications;

public class DeviceTokenRequest
{
    [Required(ErrorMessage = "Device token is required")]
    [StringLength(255)]
    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Device ID is required")]
    [StringLength(100)]
    public string DeviceId { get; set; } = "";

    [StringLength(50)]
    public string? Platform { get; set; }

    [StringLength(100)]
    public string? DeviceName { get; set; }

    [StringLength(50)]
    public string? AppVersion { get; set; }

    [StringLength(100)]
    public string? OsVersion { get; set; }
}