namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Severity levels for alerts, indicating the urgency and importance of the alert condition.
/// </summary>
public enum AlertSeverity
{
    /// <summary>
    /// Informational alert that does not require immediate attention.
    /// </summary>
    Info = 0,

    /// <summary>
    /// Warning alert that indicates a potential issue that should be monitored.
    /// </summary>
    Warning = 1,

    /// <summary>
    /// Error alert that indicates a problem requiring attention.
    /// </summary>
    Error = 2,

    /// <summary>
    /// Critical alert that requires immediate action.
    /// </summary>
    Critical = 3
}