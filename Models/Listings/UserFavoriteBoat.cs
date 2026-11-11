using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

/// <summary>
/// Represents a user's favorite boat model (design specifications).
/// Separate from UserFavorite which tracks favorite boat listings (boats for sale).
/// </summary>
public class UserFavoriteBoat
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// References Boat.Id (the boat model/design, not a listing for sale)
    /// </summary>
    [Required]
    public int BoatId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    public string? Notes { get; set; }

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatId))]
    public virtual Boat? Boat { get; set; }
}
