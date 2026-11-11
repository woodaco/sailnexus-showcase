using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Subscription;

/// <summary>
/// W1-2: idempotency record for Stripe webhook events.
/// Stripe re-delivers any event whose 2xx ack times out; without this guard
/// the same <c>checkout.session.completed</c> can be processed twice and
/// re-write <c>StripeSubscriptionId</c> + emit duplicate
/// <see cref="SubscriptionHistory"/> rows.
///
/// The <c>SubscriptionController.HandleStripeWebhook</c> entry point checks
/// the row by <see cref="EventId"/>, processes only if absent, and inserts
/// on success. Retention is bounded by an out-of-band cleanup job (events
/// older than 30 days are pruned).
/// </summary>
public class ProcessedStripeEvent
{
    [Key]
    [MaxLength(255)]
    public required string EventId { get; set; }

    [Required]
    [MaxLength(100)]
    public required string EventType { get; set; }

    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
