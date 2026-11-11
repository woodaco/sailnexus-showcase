namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing an admin audit log entry for tracking administrative actions.
/// </summary>
public class AdminAuditLogDto
{
    /// <summary>
    /// Unique identifier for the audit log entry.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The action that was performed (e.g., "Create", "Update", "Delete").
    /// </summary>
    public string Action { get; set; } = "";

    /// <summary>
    /// Type of entity that was affected (e.g., "BoatListing", "User", "ScraperConfiguration").
    /// </summary>
    public string? EntityType { get; set; }

    /// <summary>
    /// ID of the affected entity.
    /// </summary>
    public string? EntityId { get; set; }

    /// <summary>
    /// ID of the user who performed the action.
    /// </summary>
    public string UserId { get; set; } = "";

    /// <summary>
    /// Email address of the user who performed the action.
    /// </summary>
    public string? UserEmail { get; set; }

    /// <summary>
    /// IP address from which the action was performed.
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent string of the client.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Timestamp when the action was performed.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Additional details about the action.
    /// </summary>
    public string? Details { get; set; }

    /// <summary>
    /// JSON-serialized previous values before the change.
    /// </summary>
    public string? OldValues { get; set; }

    /// <summary>
    /// JSON-serialized new values after the change.
    /// </summary>
    public string? NewValues { get; set; }
}