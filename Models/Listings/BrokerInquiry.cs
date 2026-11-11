using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// User inquiry sent to a broker about a boat listing
/// </summary>
public class BrokerInquiry
{
    public int Id { get; set; }

    /// <summary>
    /// Optional - user may not be logged in when inquiring
    /// </summary>
    public int? UserId { get; set; }

    [Required]
    public int BoatListingId { get; set; }

    [Required]
    [MaxLength(100)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string UserEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? UserPhone { get; set; }

    /// <summary>
    /// Preferred contact method: Email, Phone, Either
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string PreferredContactMethod { get; set; } = "Email";

    [Required]
    [MaxLength(2000)]
    public string Message { get; set; } = string.Empty;

    public DateTime SentDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether the inquiry has been forwarded to the broker
    /// </summary>
    public bool IsForwarded { get; set; }

    public DateTime? ForwardedDate { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
