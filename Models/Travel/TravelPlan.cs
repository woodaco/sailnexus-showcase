using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Travel;

/// <summary>
/// Saved travel plan for a user visiting a boat listing
/// </summary>
public class TravelPlan
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    public int? BoatListingId { get; set; }

    [MaxLength(200)]
    public string? BoatTitle { get; set; }

    /// <summary>
    /// Travel method: Driving, Flying
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string TravelMethod { get; set; } = "Driving";

    [Column(TypeName = "decimal(18,2)")]
    public decimal EstimatedCost { get; set; }

    public int Travelers { get; set; } = 1;

    public DateTime TravelDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// JSON serialized driving details (distance, fuel cost, hotel cost, etc.)
    /// </summary>
    public string? DrivingDetailsJson { get; set; }

    /// <summary>
    /// JSON serialized flight details (flight cost, car rental, airports, etc.)
    /// </summary>
    public string? FlightDetailsJson { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }
}
