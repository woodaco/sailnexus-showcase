namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Response DTO returned after successfully creating a price alert.
/// </summary>
public class PriceAlertCreatedResponse
{
    /// <summary>
    /// Unique identifier of the newly created alert.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// ID of the listing being monitored.
    /// </summary>
    public int ListingId { get; set; }

    /// <summary>
    /// Title of the listing being monitored.
    /// </summary>
    public string ListingTitle { get; set; } = string.Empty;

    /// <summary>
    /// Current price of the listing at the time of alert creation.
    /// </summary>
    public decimal CurrentPrice { get; set; }

    /// <summary>
    /// Target price threshold that will trigger the alert.
    /// </summary>
    public decimal TargetPrice { get; set; }

    /// <summary>
    /// Type of price change that triggers the alert.
    /// </summary>
    public DataQualityAlertType AlertType { get; set; }

    /// <summary>
    /// Whether the alert is currently active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Date when the alert was created.
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    /// Confirmation message for the user.
    /// </summary>
    public string Message { get; set; } = string.Empty;
}