using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Subscription;

/// <summary>
/// Represents historical events for user subscriptions
/// </summary>
public class SubscriptionHistory
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the user subscription
    /// </summary>
    public int UserSubscriptionId { get; set; }
    [ForeignKey(nameof(UserSubscriptionId))]
    public virtual UserSubscription? UserSubscription { get; set; }

    /// <summary>
    /// Subscription ID
    /// </summary>
    public int SubscriptionId { get; set; }

    /// <summary>
    /// User ID referencing User.Id (internal business entity reference)
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// Reference to the user's AspNetUserId (external identity reference)
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string AspNetUserId { get; set; }

    /// <summary>
    /// Navigation property to User entity (via UserId foreign key)
    /// </summary>
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    /// <summary>
    /// Event type (created, updated, canceled, renewed, etc.)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string EventType { get; set; }

    /// <summary>
    /// Action performed
    /// </summary>
    [Required]
    [MaxLength(50)]
    public required string Action { get; set; }

    /// <summary>
    /// Event description
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Previous subscription status
    /// </summary>
    [MaxLength(50)]
    public string? PreviousStatus { get; set; }

    /// <summary>
    /// New subscription status
    /// </summary>
    [MaxLength(50)]
    public string? NewStatus { get; set; }

    [MaxLength(255)]
    public string? PreviousPlanId { get; set; }

    [MaxLength(255)]
    public string? NewPlanId { get; set; }

    /// <summary>
    /// Amount involved in this event (in cents)
    /// </summary>
    public long? AmountCents { get; set; }

    /// <summary>
    /// Amount as decimal
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? Amount { get; set; }

    /// <summary>
    /// Currency for the amount
    /// </summary>
    [MaxLength(3)]
    public string? Currency { get; set; }

    /// <summary>
    /// Stripe event ID that triggered this history entry
    /// </summary>
    [MaxLength(255)]
    public string? StripeEventId { get; set; }

    /// <summary>
    /// Event metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? EventMetadata { get; set; }

    /// <summary>
    /// Metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? Metadata { get; set; }

    /// <summary>
    /// Error details if the event failed
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ErrorDetails { get; set; }

    /// <summary>
    /// Whether this event was successful
    /// </summary>
    public bool IsSuccess { get; set; } = true;

    /// <summary>
    /// When this event occurred
    /// </summary>
    public DateTime EventDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this record was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// IP address of the user when event occurred
    /// </summary>
    [MaxLength(45)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent when event occurred
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }
}
