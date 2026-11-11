using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Subscription;

public class PaymentRecord
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    // Navigation property - relationship configured in PaymentRecordMap
    public virtual User? User { get; set; }

    [Required]
    [MaxLength(100)]
    public string StripePaymentIntentId { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [MaxLength(3)]
    public string Currency { get; set; } = "USD";

    [MaxLength(50)]
    public string Status { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? FailureMessage { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? RefundedAmount { get; set; }

    [MaxLength(50)]
    public string? RefundStatus { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(100)]
    public string? SubscriptionId { get; set; }

    [MaxLength(100)]
    public string? InvoiceId { get; set; }

    [MaxLength(100)]
    public string? CustomerId { get; set; }

    [MaxLength(500)]
    public string? ReceiptUrl { get; set; }

    public bool IsDisputed { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 };
}
