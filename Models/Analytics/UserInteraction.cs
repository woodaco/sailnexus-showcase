using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

public class UserInteraction
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    public int? BoatListingId { get; set; }

    [Required]
    [MaxLength(50)]
    public string InteractionType { get; set; } = ""; // view, favorite, share, contact_broker, etc.

    [MaxLength(1000)]
    public string? Details { get; set; } // JSON data about the interaction

    public DateTime InteractionDate { get; set; } = DateTime.UtcNow;

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    [MaxLength(500)]
    public string? Referrer { get; set; }

    // Duration for time-based interactions (like viewing)
    public TimeSpan? Duration { get; set; }

    // Missing properties for RecommendationService
    [MaxLength(1000)]
    public string? Properties { get; set; } // JSON data about the interaction

    public int? BoatId { get; set; }

    // Navigation properties
    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;

    [ForeignKey(nameof(BoatListingId))]
    public BoatListing? BoatListing { get; set; }
}
