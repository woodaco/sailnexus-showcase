namespace SailNexus.DTOs.Location;

/// <summary>
/// Travel cost and logistics analysis for boat inspection trips
/// </summary>
public class TravelAnalysisDto
{
    public int BoatListingId { get; set; }
    public string BoatTitle { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;

    public double Distance { get; set; } // Miles

    public DrivingRouteDto? DrivingOption { get; set; }
    public FlightTravelDto? FlightOption { get; set; }

    public string RecommendedMethod { get; set; } = "Driving"; // Driving, Flying, Shipping
    public decimal RecommendedCost { get; set; }
    public string RecommendationReason { get; set; } = string.Empty;

    public List<string> LogisticsNotes { get; set; } = new();
    public List<string> TravelTips { get; set; } = new();

    public ShippingCostDto? BoatShippingCosts { get; set; }
}

/// <summary>
/// Driving route calculation details
/// </summary>
public class DrivingRouteDto
{
    public double Distance { get; set; } // Miles
    public double EstimatedTimeHours { get; set; }
    public decimal FuelCost { get; set; }
    public decimal TollEstimate { get; set; }
    public decimal FoodCost { get; set; }
    public decimal TotalCost { get; set; }
    public List<string> RouteNotes { get; set; } = new();
    public bool RequiresOvernight { get; set; }
    public int OvernightNights { get; set; }
    public decimal? HotelCost { get; set; }
}

/// <summary>
/// Flight travel option details
/// </summary>
public class FlightTravelDto
{
    public string NearestAirport { get; set; } = string.Empty;
    public double AirportDistance { get; set; } // Miles
    public decimal EstimatedFlightCost { get; set; }
    public double TotalTravelTime { get; set; } // Hours
    public List<FlightOptionDto> FlightOptions { get; set; } = new();
    public decimal? CarRentalCost { get; set; }
    public decimal TotalCost { get; set; }
}

/// <summary>
/// Individual flight option
/// </summary>
public class FlightOptionDto
{
    public string FromAirport { get; set; } = string.Empty;
    public string ToAirport { get; set; } = string.Empty;
    public DateTime? DepartureTime { get; set; }
    public DateTime? ArrivalTime { get; set; }
    public decimal Price { get; set; }
    public string Airline { get; set; } = string.Empty;
    public int Stops { get; set; }
    public string Duration { get; set; } = string.Empty;
    public string? BookingUrl { get; set; }
}

/// <summary>
/// Boat shipping cost analysis
/// </summary>
public class ShippingCostDto
{
    public decimal OverlandCost { get; set; }
    public decimal? SeaTransportCost { get; set; }
    public double Distance { get; set; }
    public string RecommendedMethod { get; set; } = "Overland";
    public List<string> Requirements { get; set; } = new();
    public List<string> Considerations { get; set; } = new();
    public int EstimatedDays { get; set; }
}
