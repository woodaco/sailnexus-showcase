using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Subscription;

public class UserPaymentMethod
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    // Navigation property - relationship configured in UserPaymentMethodMap
    public virtual User? User { get; set; }

    [Required]
    [MaxLength(100)]
    public string StripePaymentMethodId { get; set; } = string.Empty;

    [MaxLength(4)]
    public string? CardLast4 { get; set; }

    [MaxLength(50)]
    public string? CardBrand { get; set; }

    public int ExpiryMonth { get; set; }

    public int ExpiryYear { get; set; }

    public bool IsDefault { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public bool IsActive { get; set; } = true;

    [MaxLength(100)]
    public string? PostalCode { get; set; }

    [MaxLength(2)]
    public string? Country { get; set; }
}
