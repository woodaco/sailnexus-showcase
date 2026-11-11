namespace SailNexus.DTOs.Notifications;

public class MaintenanceNotificationRequest
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime ScheduledStart { get; set; }
    public DateTime ScheduledEnd { get; set; }
    public string Severity { get; set; } = "Info"; // Info, Warning, Critical
    public bool NotifyAllUsers { get; set; } = true;
    public List<string>? SpecificUserIds { get; set; }
    public bool SendEmail { get; set; } = true;
    public bool SendPush { get; set; } = true;
    public DateTime? MaintenanceStart { get; set; }
    public DateTime? MaintenanceEnd { get; set; }
    public string? ImpactDescription { get; set; }
    public List<string>? AffectedServices { get; set; }
    public string? NotificationLevel { get; set; }
    public DateTime? SendAt { get; set; }
}