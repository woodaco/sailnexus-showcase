namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Represents a market alert for the analytics dashboard.
/// </summary>
public class MarketAlertDto
{
    /// <summary>
    /// Unique identifier for the alert.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Short title summarizing the alert.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Detailed description of the alert condition.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Type of alert: "opportunity", "alert", or "success".
    /// </summary>
    public string Type { get; set; } = "alert";

    /// <summary>
    /// Suggested action text for the user.
    /// </summary>
    public string Action { get; set; } = "View Details";

    /// <summary>
    /// Severity level: "low", "medium", or "high".
    /// </summary>
    public string Severity { get; set; } = "medium";

    /// <summary>
    /// Timestamp when the alert was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Category of the alert (e.g., "price", "inventory", "trend").
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Numeric value related to the alert condition.
    /// </summary>
    public decimal? RelatedValue { get; set; }

    /// <summary>
    /// Type of entity the alert relates to (e.g., "boat", "make", "region").
    /// </summary>
    public string? RelatedEntityType { get; set; }

    /// <summary>
    /// ID of the related entity, if applicable.
    /// </summary>
    public int? RelatedEntityId { get; set; }

    /// <summary>
    /// Whether the user has viewed/acknowledged this alert.
    /// </summary>
    public bool IsRead { get; set; }

    /// <summary>
    /// Whether the alert is currently active.
    /// </summary>
    public bool IsActive { get; set; } = true;
}
