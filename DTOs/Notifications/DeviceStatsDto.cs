namespace SailNexus.DTOs.Notifications;

public class DeviceStatsDto
{
    public int TotalDevices { get; set; }
    public int ActiveDevices { get; set; }
    public int InactiveDevices { get; set; }
    public Dictionary<string, int> DevicesByPlatform { get; set; } = new();
    public Dictionary<string, int> DevicesByType { get; set; } = new();
    public int DevicesRegisteredToday { get; set; }
    public int DevicesRegisteredThisWeek { get; set; }
    public int DevicesRegisteredThisMonth { get; set; }
    public DateTime LastUpdated { get; set; }
}