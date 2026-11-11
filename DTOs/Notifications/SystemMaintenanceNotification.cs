namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Notification for system maintenance events
/// </summary>
public class SystemMaintenanceNotification
{
    /// <summary>
    /// Unique identifier for the maintenance notification
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Title of the maintenance notification
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Detailed message about the maintenance
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// When the maintenance is scheduled to start
    /// </summary>
    public DateTime MaintenanceStartTime { get; set; }

    /// <summary>
    /// When the maintenance is expected to end
    /// </summary>
    public DateTime MaintenanceEndTime { get; set; }

    /// <summary>
    /// Description of the impact during maintenance
    /// </summary>
    public string? ImpactDescription { get; set; }

    /// <summary>
    /// Notification level (info, warning, critical)
    /// </summary>
    public string NotificationLevel { get; set; } = "info";

    /// <summary>
    /// When to send this notification
    /// </summary>
    public DateTime SendAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Estimated duration of maintenance in minutes
    /// </summary>
    public int EstimatedDurationMinutes { get; set; }

    /// <summary>
    /// Priority level of the maintenance (Low, Medium, High, Critical)
    /// </summary>
    public MaintenancePriority Priority { get; set; } = MaintenancePriority.Medium;

    /// <summary>
    /// Type of maintenance being performed
    /// </summary>
    public MaintenanceType Type { get; set; } = MaintenanceType.Planned;

    /// <summary>
    /// Services that will be affected during maintenance
    /// </summary>
    public List<string> AffectedServices { get; set; } = new();

    /// <summary>
    /// Whether the system will be completely down during maintenance
    /// </summary>
    public bool IsSystemDown { get; set; }

    /// <summary>
    /// URL for more information about the maintenance
    /// </summary>
    public string? StatusPageUrl { get; set; }

    /// <summary>
    /// Contact information for maintenance inquiries
    /// </summary>
    public string? ContactInfo { get; set; }

    /// <summary>
    /// Whether to send email notifications
    /// </summary>
    public bool SendEmail { get; set; } = true;

    /// <summary>
    /// Whether to send push notifications
    /// </summary>
    public bool SendPush { get; set; } = true;

    /// <summary>
    /// Whether to send SMS notifications
    /// </summary>
    public bool SendSms { get; set; } = false;

    /// <summary>
    /// When this notification was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Who created this maintenance notification
    /// </summary>
    public string CreatedBy { get; set; } = "";
}

/// <summary>
/// Priority levels for system maintenance
/// </summary>
public enum MaintenancePriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

/// <summary>
/// Types of system maintenance
/// </summary>
public enum MaintenanceType
{
    Planned = 0,
    Emergency = 1,
    Routine = 2,
    Security = 3,
    Performance = 4
}