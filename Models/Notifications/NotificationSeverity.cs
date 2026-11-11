namespace SailNexus.Models.Notifications;

/// <summary>
/// Severity level attached to a <see cref="NotificationEvent"/>. Assigned at
/// match time by <c>SeverityRules</c>. Drives SMS gating (Urgent only),
/// push priority flag, quiet-hours override (Urgent bypasses quiet hours),
/// email subject decoration, and inbox icon color.
/// </summary>
public enum NotificationSeverity : byte
{
    Info = 1,
    Notable = 2,
    Urgent = 3
}
