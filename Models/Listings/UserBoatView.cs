using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Tracks when a user views a boat listing for the "Recently Viewed" dashboard feature.
/// Each record represents a single view event with a timestamp.
/// </summary>
public class UserBoatView
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// References BoatListing.Id - the specific listing that was viewed
    /// </summary>
    [Required]
    public int BoatListingId { get; set; }

    /// <summary>
    /// Timestamp of when the user viewed the listing (UTC)
    /// </summary>
    public DateTime ViewedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
