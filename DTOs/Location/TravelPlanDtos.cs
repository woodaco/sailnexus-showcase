using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Location;

public class SaveTravelPlanRequest
{
    [Required]
    public int BoatListingId { get; set; }

    public string? BoatTitle { get; set; }

    [Required]
    [StringLength(50)]
    public string TravelMethod { get; set; } = "Driving";

    public decimal EstimatedCost { get; set; }

    [Range(1, 10)]
    public int Travelers { get; set; } = 1;

    [Required]
    public DateTime TravelDate { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    /// <summary>
    /// JSON serialized driving details
    /// </summary>
    public string? DrivingDetailsJson { get; set; }

    /// <summary>
    /// JSON serialized flight details
    /// </summary>
    public string? FlightDetailsJson { get; set; }
}

/// <summary>
/// Saved travel plan response
/// </summary>
public class TravelPlanDto
{
    public int Id { get; set; }
    public int? BoatListingId { get; set; }
    public string? BoatTitle { get; set; }
    public string TravelMethod { get; set; } = "Driving";
    public decimal EstimatedCost { get; set; }
    public int Travelers { get; set; }
    public DateTime TravelDate { get; set; }
    public string? Notes { get; set; }
    public string? DrivingDetailsJson { get; set; }
    public string? FlightDetailsJson { get; set; }
    public DateTime CreatedDate { get; set; }

    // Derived from BoatListing
    public string? BoatLocation { get; set; }
    public string? BoatMainImageUrl { get; set; }
    public decimal? BoatPrice { get; set; }
}
