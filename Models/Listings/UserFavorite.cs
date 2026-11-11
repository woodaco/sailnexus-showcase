using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class UserFavorite
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    public int BoatListingId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    public string? Notes { get; set; }

    /// <summary>
    /// User-declared buying intent for this favorite. Defaults to
    /// <see cref="InterestStatus.Watching"/> when a boat is first favorited
    /// and is auto-promoted to <see cref="InterestStatus.Pursuing"/> on
    /// committing actions (broker inquiry, showing request). Drives the
    /// voyage hero active-pursuit styling and the next-best-action CTAs.
    /// </summary>
    public InterestStatus Status { get; set; } = InterestStatus.Watching;

    /// <summary>
    /// Timestamp of the last <see cref="Status"/> change. Used by the
    /// FavoriteCollector to emit InterestStatusChanged journey events
    /// incrementally without re-emitting for unchanged rows.
    /// </summary>
    public DateTime StatusChangedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
