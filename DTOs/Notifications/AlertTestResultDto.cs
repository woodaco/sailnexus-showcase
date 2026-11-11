namespace SailNexus.DTOs.Notifications;

/// <summary>
/// DTO representing the result of testing an alert configuration.
/// </summary>
public class AlertTestResultDto
{
    /// <summary>
    /// Unique identifier of the alert that was tested.
    /// </summary>
    public int AlertId { get; set; }

    /// <summary>
    /// Name of the alert that was tested.
    /// </summary>
    public string AlertName { get; set; } = "";

    /// <summary>
    /// Whether the alert would have been triggered under current conditions.
    /// </summary>
    public bool IsTriggered { get; set; }

    /// <summary>
    /// Result message explaining the test outcome.
    /// </summary>
    public string Message { get; set; } = "";
}