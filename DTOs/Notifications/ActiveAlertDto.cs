namespace SailNexus.DTOs.Notifications;

/// <summary>
/// DTO representing an active triggered alert that requires attention.
/// </summary>
public class ActiveAlertDto
{
    public int AlertId { get; set; }

    /// <summary>
    /// Display name of the alert.
    /// </summary>
    public string AlertName { get; set; } = "";

    /// <summary>
    /// Name of the scraper that triggered the alert.
    /// </summary>
    public string ScraperName { get; set; } = "";

    /// <summary>
    /// Type of alert (e.g., "QualityDrop", "HighErrorRate").
    /// </summary>
    public string AlertType { get; set; } = "";

    /// <summary>
    /// Detailed message describing the alert condition.
    /// </summary>
    public string Message { get; set; } = "";

    /// <summary>
    /// Severity level of the alert (e.g., "Info", "Warning", "Error", "Critical").
    /// </summary>
    public string Severity { get; set; } = "";

    /// <summary>
    /// Timestamp when the alert was triggered.
    /// </summary>
    public DateTime TriggeredAt { get; set; }
}