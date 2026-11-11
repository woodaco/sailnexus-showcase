namespace SailNexus.Models.Enums;

/// <summary>
/// Severity levels for data quality alerts and issue reports.
/// Distinct from DTOs.Notifications.AlertSeverity which is for user-facing notification severity.
/// </summary>
public enum DataQualityAlertSeverity
{
    /// <summary>Minor issue, informational only</summary>
    Low = 0,
    /// <summary>Moderate issue that should be reviewed</summary>
    Medium = 1,
    /// <summary>Significant issue requiring attention</summary>
    High = 2,
    /// <summary>Non-critical but notable issue</summary>
    Warning = 3,
    /// <summary>Critical issue that may affect data integrity</summary>
    Critical = 4
}
