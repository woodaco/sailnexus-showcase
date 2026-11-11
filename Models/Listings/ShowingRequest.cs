using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Request to schedule an in-person viewing of a boat
/// </summary>
public class ShowingRequest
{
    public int Id { get; set; }

    /// <summary>
    /// Optional - user may not be logged in when requesting
    /// </summary>
    public int? UserId { get; set; }

    [Required]
    public int BoatListingId { get; set; }

    [Required]
    [MaxLength(100)]
    public string ContactName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [EmailAddress]
    public string ContactEmail { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    [Required]
    public DateTime PreferredDate1 { get; set; }

    public DateTime? PreferredDate2 { get; set; }

    public DateTime? PreferredDate3 { get; set; }

    /// <summary>
    /// Preferred time slot: Morning, Afternoon, Evening, Flexible
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string PreferredTimeSlot { get; set; } = "Flexible";

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Status: Pending, Confirmed, Completed, Cancelled
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Pending";

    public DateTime? ConfirmedDate { get; set; }

    public DateTime RequestDate { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
