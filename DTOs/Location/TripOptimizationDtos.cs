using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Location;

/// <summary>
/// Request to optimize a multi-boat trip
/// </summary>
public class OptimizeTripRequest
{
    /// <summary>
    /// List of boat listing IDs to visit
    /// </summary>
    [Required]
    [MinLength(1, ErrorMessage = "At least one boat must be selected")]
    public List<int> BoatIds { get; set; } = new();

    /// <summary>
    /// User's starting location latitude (optional - will use home location if not provided)
    /// </summary>
    public double? StartLatitude { get; set; }

    /// <summary>
    /// User's starting location longitude (optional - will use home location if not provided)
    /// </summary>
    public double? StartLongitude { get; set; }

    /// <summary>
    /// User's starting city (for display purposes)
    /// </summary>
    public string? StartCity { get; set; }

    /// <summary>
    /// User's starting state (for display purposes)
    /// </summary>
    public string? StartState { get; set; }

    /// <summary>
    /// Whether the user should return to the starting point
    /// </summary>
    public bool ReturnToStart { get; set; } = true;

    /// <summary>
    /// Planned trip date (affects seasonal pricing)
    /// </summary>
    public DateTime? TripDate { get; set; }

    /// <summary>
    /// Number of travelers (affects hotel costs)
    /// </summary>
    [Range(1, 10)]
    public int Travelers { get; set; } = 1;

    /// <summary>
    /// Preferred travel method: "Driving", "Flying", or "Auto" (let system decide)
    /// </summary>
    public string PreferredMethod { get; set; } = "Auto";

    /// <summary>
    /// User's travel budget (optional - for recommendations)
    /// </summary>
    public decimal? Budget { get; set; }
}

/// <summary>
/// Response containing the optimized trip route
/// </summary>
public class TripOptimizationDto
{
    /// <summary>
    /// Unique identifier for this optimization result
    /// </summary>
    public string OptimizationId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Timestamp when optimization was calculated
    /// </summary>
    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Starting point name
    /// </summary>
    public string StartingPoint { get; set; } = string.Empty;

    /// <summary>
    /// Starting coordinates
    /// </summary>
    public double StartLatitude { get; set; }
    public double StartLongitude { get; set; }

    /// <summary>
    /// Whether the trip returns to start
    /// </summary>
    public bool ReturnsToStart { get; set; }

    /// <summary>
    /// Number of boats in the trip
    /// </summary>
    public int BoatCount { get; set; }

    /// <summary>
    /// Ordered list of stops (optimized route)
    /// </summary>
    public List<TripStopDto> Stops { get; set; } = new();

    /// <summary>
    /// Route segments between stops
    /// </summary>
    public List<OptimizedRouteSegmentDto> Segments { get; set; } = new();

    /// <summary>
    /// Total trip statistics
    /// </summary>
    public TripSummaryDto Summary { get; set; } = new();

    /// <summary>
    /// Recommended travel method for the entire trip
    /// </summary>
    public string RecommendedMethod { get; set; } = "Driving";

    /// <summary>
    /// Estimated cost using the recommended method
    /// </summary>
    public decimal RecommendedCost { get; set; }

    /// <summary>
    /// Why this method was recommended
    /// </summary>
    public string RecommendationReason { get; set; } = string.Empty;

    /// <summary>
    /// Driving-specific details for the entire trip
    /// </summary>
    public TripDrivingDetailsDto? DrivingDetails { get; set; }

    /// <summary>
    /// Flying-specific details for the entire trip
    /// </summary>
    public TripFlyingDetailsDto? FlyingDetails { get; set; }

    /// <summary>
    /// Cost comparison between methods
    /// </summary>
    public TripCostComparisonDto CostComparison { get; set; } = new();

    /// <summary>
    /// Logistics notes and recommendations
    /// </summary>
    public List<string> LogisticsNotes { get; set; } = new();

    /// <summary>
    /// Travel tips for the trip
    /// </summary>
    public List<string> TravelTips { get; set; } = new();

    /// <summary>
    /// Warnings or considerations
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Whether optimization was successful
    /// </summary>
    public bool IsSuccess { get; set; } = true;

    /// <summary>
    /// Error message if optimization failed
    /// </summary>
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Individual stop in the optimized trip
/// </summary>
public class TripStopDto
{
    /// <summary>
    /// Order in the optimized route (1-based)
    /// </summary>
    public int StopNumber { get; set; }

    public int BoatListingId { get; set; }

    /// <summary>
    /// Boat title (Year Make Model)
    /// </summary>
    public string BoatTitle { get; set; } = string.Empty;

    public decimal? BoatPrice { get; set; }

    /// <summary>
    /// Boat main image URL
    /// </summary>
    public string? BoatImageUrl { get; set; }

    /// <summary>
    /// Location name
    /// </summary>
    public string Location { get; set; } = string.Empty;

    public string? City { get; set; }

    public string? State { get; set; }

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    /// <summary>
    /// Distance from previous stop (miles)
    /// </summary>
    public double DistanceFromPrevious { get; set; }

    /// <summary>
    /// Cumulative distance from start (miles)
    /// </summary>
    public double CumulativeDistance { get; set; }

    /// <summary>
    /// Estimated driving time from previous stop (hours)
    /// </summary>
    public double DrivingTimeFromPrevious { get; set; }

    /// <summary>
    /// Cumulative driving time from start (hours)
    /// </summary>
    public double CumulativeDrivingTime { get; set; }

    /// <summary>
    /// Travel cost to reach this stop from previous
    /// </summary>
    public decimal TravelCostFromPrevious { get; set; }

    /// <summary>
    /// Cumulative travel cost from start
    /// </summary>
    public decimal CumulativeTravelCost { get; set; }

    /// <summary>
    /// Recommended time to spend at this stop (hours)
    /// </summary>
    public double RecommendedTimeAtStop { get; set; } = 2;

    /// <summary>
    /// Notes specific to this stop
    /// </summary>
    public List<string> Notes { get; set; } = new();
}

/// <summary>
/// Segment between two stops in the route
/// </summary>
public class OptimizedRouteSegmentDto
{
    /// <summary>
    /// Segment number (1-based)
    /// </summary>
    public int SegmentNumber { get; set; }

    /// <summary>
    /// Starting point name
    /// </summary>
    public string FromLocation { get; set; } = string.Empty;

    /// <summary>
    /// From coordinates
    /// </summary>
    public double FromLatitude { get; set; }
    public double FromLongitude { get; set; }

    /// <summary>
    /// Destination name
    /// </summary>
    public string ToLocation { get; set; } = string.Empty;

    /// <summary>
    /// To coordinates
    /// </summary>
    public double ToLatitude { get; set; }
    public double ToLongitude { get; set; }

    /// <summary>
    /// Distance (miles)
    /// </summary>
    public double Distance { get; set; }

    /// <summary>
    /// Driving time (hours)
    /// </summary>
    public double DrivingTimeHours { get; set; }

    /// <summary>
    /// Recommended travel method for this segment
    /// </summary>
    public string RecommendedMethod { get; set; } = "Driving";

    /// <summary>
    /// Estimated cost for this segment
    /// </summary>
    public decimal EstimatedCost { get; set; }

    /// <summary>
    /// Whether overnight stay is recommended
    /// </summary>
    public bool RequiresOvernight { get; set; }

    /// <summary>
    /// Notes for this segment
    /// </summary>
    public List<string> Notes { get; set; } = new();
}

/// <summary>
/// Summary statistics for the entire trip
/// </summary>
public class TripSummaryDto
{
    /// <summary>
    /// Total distance (miles)
    /// </summary>
    public double TotalDistance { get; set; }

    /// <summary>
    /// Total driving time (hours)
    /// </summary>
    public double TotalDrivingTime { get; set; }

    /// <summary>
    /// Estimated total travel cost
    /// </summary>
    public decimal TotalTravelCost { get; set; }

    /// <summary>
    /// Number of overnight stays recommended
    /// </summary>
    public int OvernightStays { get; set; }

    /// <summary>
    /// Total hotel cost estimate
    /// </summary>
    public decimal HotelCost { get; set; }

    /// <summary>
    /// Fuel cost estimate
    /// </summary>
    public decimal FuelCost { get; set; }

    /// <summary>
    /// Food cost estimate
    /// </summary>
    public decimal FoodCost { get; set; }

    /// <summary>
    /// Toll estimate
    /// </summary>
    public decimal TollCost { get; set; }

    public int TripDays { get; set; }

    /// <summary>
    /// Total combined boat value being inspected
    /// </summary>
    public decimal TotalBoatValue { get; set; }

    /// <summary>
    /// Average cost per boat inspection
    /// </summary>
    public decimal CostPerBoat { get; set; }
}

/// <summary>
/// Driving-specific trip details
/// </summary>
public class TripDrivingDetailsDto
{
    public double TotalMiles { get; set; }

    public double TotalDrivingHours { get; set; }

    public decimal FuelCost { get; set; }

    /// <summary>
    /// Toll estimate
    /// </summary>
    public decimal TollCost { get; set; }

    public decimal FoodCost { get; set; }

    public decimal HotelCost { get; set; }

    public decimal TotalCost { get; set; }

    /// <summary>
    /// Overnight stays needed
    /// </summary>
    public int OvernightStays { get; set; }

    public int TripDays { get; set; }

    /// <summary>
    /// Pros of driving
    /// </summary>
    public List<string> Pros { get; set; } = new();

    /// <summary>
    /// Cons of driving
    /// </summary>
    public List<string> Cons { get; set; } = new();
}

/// <summary>
/// Flying-specific trip details
/// </summary>
public class TripFlyingDetailsDto
{
    /// <summary>
    /// Estimated flight costs
    /// </summary>
    public decimal FlightCost { get; set; }

    /// <summary>
    /// Car rental days needed
    /// </summary>
    public int CarRentalDays { get; set; }

    public decimal CarRentalCost { get; set; }

    public decimal HotelCost { get; set; }

    public decimal TotalCost { get; set; }

    /// <summary>
    /// Recommended departure airport
    /// </summary>
    public string DepartureAirport { get; set; } = string.Empty;

    /// <summary>
    /// Recommended arrival airport
    /// </summary>
    public string ArrivalAirport { get; set; } = string.Empty;

    public int TripDays { get; set; }

    /// <summary>
    /// Pros of flying
    /// </summary>
    public List<string> Pros { get; set; } = new();

    /// <summary>
    /// Cons of flying
    /// </summary>
    public List<string> Cons { get; set; } = new();
}

/// <summary>
/// Cost comparison between travel methods
/// </summary>
public class TripCostComparisonDto
{
    public decimal DrivingTotalCost { get; set; }

    public decimal FlyingTotalCost { get; set; }

    /// <summary>
    /// Cost difference (flying - driving, positive means driving is cheaper)
    /// </summary>
    public decimal CostDifference { get; set; }

    /// <summary>
    /// Time difference in hours (flying - driving, negative means flying is faster)
    /// </summary>
    public double TimeDifferenceHours { get; set; }

    public string CheaperMethod { get; set; } = "Driving";

    public string FasterMethod { get; set; } = "Flying";

    public string RecommendationSummary { get; set; } = string.Empty;
}

public class SaveOptimizedTripRequest
{
    /// <summary>
    /// Trip name
    /// </summary>
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The optimization result to save
    /// </summary>
    [Required]
    public TripOptimizationDto Optimization { get; set; } = new();

    /// <summary>
    /// Planned trip date
    /// </summary>
    public DateTime? TripDate { get; set; }

    /// <summary>
    /// User notes
    /// </summary>
    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Saved optimized trip response
/// </summary>
public class OptimizedTripDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int BoatCount { get; set; }
    public decimal TotalCost { get; set; }
    public double TotalDistance { get; set; }
    public double TotalTimeHours { get; set; }
    public string RecommendedMethod { get; set; } = string.Empty;
    public DateTime? TripDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// JSON serialized optimization details
    /// </summary>
    public string? OptimizationDetailsJson { get; set; }
}
