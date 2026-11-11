using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;

namespace SailNexus.Services.Location;

/// <summary>
/// Shared cost arithmetic for driving / flying / shipping estimates. Was
/// previously a tangle of private helpers split between
/// LocationIntelligenceService.Travel.cs (BuildTravelCostEstimate,
/// CalculateTieredFlightCost, GetSeasonalMultiplier, GetSeasonalNote),
/// LocationIntelligenceService.TripOptimization.cs (GetNearestMajorAirport,
/// BuildLocationString, an overload of GetSeasonalMultiplier that accepts a
/// trip date), and LocationIntelligenceService.TravelAnalysis.cs.
///
/// After the T-0688 split, three sibling services consume the same arithmetic:
/// LocationScoringService (per-boat travel-cost component),
/// TravelAnalysisService (single-boat detailed analysis), and
/// TripOptimizationService (multi-stop trip planning). They share one
/// implementation here so seasonal multipliers and flight cost tiers stay in
/// lockstep.
/// </summary>
internal static class LocationTravelCostCalculator
{
    /// <summary>
    /// Fills the DrivingOption + FlightOption on the given result based on a
    /// straight-line distance (miles).
    /// </summary>
    public static void BuildTravelCostEstimate(TravelAnalysisDto result, double distance, string nearestAirport)
    {
        var seasonalMultiplier = GetSeasonalMultiplier();

        // Driving cost estimate
        var drivingTimeHours = distance / 55.0; // Average 55 mph
        var fuelCost = (decimal)(distance * 0.22); // $0.22/mile for gas (current avg)
        var tollEstimate = (decimal)(distance * 0.02); // ~$0.02/mile average toll estimate
        var foodCost = (decimal)(Math.Floor(drivingTimeHours / 4) * 15); // $15 per 4 hours of driving
        var requiresOvernight = drivingTimeHours > 6;
        var overnightNights = requiresOvernight ? (int)Math.Ceiling(drivingTimeHours / 10) : 0;
        var hotelCost = overnightNights * 130m * seasonalMultiplier; // $130/night base with seasonal adjustment

        result.DrivingOption = new DrivingRouteDto
        {
            Distance = distance,
            EstimatedTimeHours = drivingTimeHours,
            FuelCost = fuelCost,
            TollEstimate = tollEstimate,
            FoodCost = foodCost,
            TotalCost = fuelCost + tollEstimate + foodCost + hotelCost,
            RequiresOvernight = requiresOvernight,
            OvernightNights = overnightNights,
            HotelCost = requiresOvernight ? hotelCost : null,
            RouteNotes = new List<string>()
        };

        if (drivingTimeHours < 3)
            result.DrivingOption.RouteNotes.Add("Easy day trip - no overnight needed");
        else if (drivingTimeHours < 6)
            result.DrivingOption.RouteNotes.Add("Moderate drive - plan for breaks");
        else if (drivingTimeHours < 10)
            result.DrivingOption.RouteNotes.Add("Long drive - overnight stay recommended");
        else
            result.DrivingOption.RouteNotes.Add("Very long drive - consider flying instead");

        // Flight cost estimate (only if distance > 200 miles)
        if (distance > 200)
        {
            var estimatedFlightCost = CalculateTieredFlightCost(distance) * seasonalMultiplier;
            var carRentalCost = 85m * seasonalMultiplier; // Base $85/day with seasonal adjustment

            result.FlightOption = new FlightTravelDto
            {
                NearestAirport = nearestAirport,
                AirportDistance = 25,
                EstimatedFlightCost = estimatedFlightCost,
                TotalTravelTime = CalculateFlightTotalTime(distance),
                CarRentalCost = carRentalCost,
                TotalCost = estimatedFlightCost + carRentalCost,
                FlightOptions = new List<FlightOptionDto>()
            };
        }
    }

    /// <summary>
    /// Pure lat/lon → travel analysis (no boat lookup). Used by the scoring
    /// service to compute the travel-cost component without re-querying the
    /// boat row. Mirrors the original CalculateTravelAnalysisAsync from
    /// LocationIntelligenceService.Travel.cs (now synchronous — there is no
    /// async work in the body, the Task return on the old surface was
    /// vestigial).
    /// </summary>
    public static TravelAnalysisDto BuildTravelAnalysis(
        IGeoSpatialEngine geoEngine,
        decimal fromLat,
        decimal fromLong,
        decimal toLat,
        decimal toLong,
        decimal? userBudget = null)
    {
        var distance = geoEngine.CalculateDistance(
            (double)fromLat, (double)fromLong,
            (double)toLat, (double)toLong
        );

        var result = new TravelAnalysisDto
        {
            Distance = distance
        };

        BuildTravelCostEstimate(result, distance, nearestAirport: "TBD");

        // Determine recommended method
        var drivingCost = result.DrivingOption!.TotalCost;
        var flyingCost = result.FlightOption?.TotalCost ?? decimal.MaxValue;

        if (distance <= 200)
        {
            result.RecommendedMethod = "Driving";
            result.RecommendedCost = drivingCost;
            result.RecommendationReason = "Short distance makes driving the most convenient option";
        }
        else if (flyingCost < drivingCost)
        {
            result.RecommendedMethod = "Flying";
            result.RecommendedCost = flyingCost;
            result.RecommendationReason = "Flying is more cost-effective for this distance";
        }
        else
        {
            result.RecommendedMethod = "Driving";
            result.RecommendedCost = drivingCost;
            result.RecommendationReason = "Driving is cost-effective for this distance";
        }

        // Generate logistics notes
        result.LogisticsNotes = new List<string>();

        if (distance < 100)
            result.LogisticsNotes.Add("Short drive - easy day trip for inspection");
        else if (distance < 300)
            result.LogisticsNotes.Add("Moderate drive - plan for overnight stay");
        else if (distance < 600)
            result.LogisticsNotes.Add("Long drive - consider flying or plan 2-day trip");
        else
            result.LogisticsNotes.Add("Long distance - flying strongly recommended");

        var seasonNote = GetSeasonalNote();
        if (!string.IsNullOrEmpty(seasonNote))
            result.LogisticsNotes.Add(seasonNote);

        // Budget comparison
        if (userBudget.HasValue)
        {
            var withinBudget = result.RecommendedCost <= userBudget.Value;
            if (withinBudget)
                result.LogisticsNotes.Add($"Trip is within your ${userBudget:N0} budget");
            else
                result.LogisticsNotes.Add($"Trip exceeds budget by ${(result.RecommendedCost - userBudget.Value):N0}");
        }

        result.TravelTips = new List<string>
        {
            result.RecommendedMethod == "Flying"
                ? "Book flights early for best rates. Consider rental car at destination."
                : "Plan rest stops every 2-3 hours. Check weather conditions before departure."
        };

        return result;
    }

    public static decimal CalculateTieredFlightCost(double distance)
    {
        // Tiered pricing: short-haul more expensive per mile, long-haul cheaper per mile
        return distance switch
        {
            < 500 => 180m + (decimal)(distance * 0.15),      // Short haul: higher per-mile cost
            < 1000 => 220m + (decimal)(distance * 0.12),     // Medium haul
            < 2000 => 280m + (decimal)(distance * 0.08),     // Long haul
            _ => 350m + (decimal)(distance * 0.05)           // Cross-country: lower per-mile cost
        };
    }

    public static double CalculateFlightTotalTime(double distance)
    {
        // Flight time + 2.5 hours airport overhead (security, boarding, baggage)
        var flightTimeHours = distance / 500.0; // Assume 500 mph average
        return flightTimeHours + 2.5;
    }

    public static decimal GetSeasonalMultiplier()
    {
        var now = DateTime.UtcNow;
        return now.Month switch
        {
            6 or 7 or 8 => 1.20m,        // Summer: +20%
            11 when now.Day > 20 => 1.25m,  // Late November (Thanksgiving): +25%
            12 => 1.25m,                  // December (holidays): +25%
            1 when now.Day < 7 => 1.25m,    // Early January (New Year): +25%
            3 => 1.10m,                   // March (spring break): +10%
            _ => 1.0m                     // Normal pricing
        };
    }

    /// <summary>
    /// Trip-date-aware overload used by TripOptimizationService — caller may
    /// supply a future trip date to evaluate seasonal pricing for that date
    /// rather than "today".
    /// </summary>
    public static decimal GetSeasonalMultiplier(DateTime? tripDate)
    {
        var date = tripDate ?? DateTime.Now;
        var month = date.Month;
        var day = date.Day;

        return month switch
        {
            6 or 7 or 8 => 1.20m,        // Summer: +20%
            11 when day > 20 => 1.25m,   // Late November (Thanksgiving): +25%
            12 => 1.25m,                  // December (holidays): +25%
            1 when day < 7 => 1.25m,     // Early January (New Year): +25%
            3 => 1.10m,                   // March (spring break): +10%
            _ => 1.0m                     // Normal pricing
        };
    }

    public static string GetSeasonalNote()
    {
        var now = DateTime.UtcNow;
        return now.Month switch
        {
            6 or 7 or 8 => "Peak summer travel season - prices are higher, book early",
            11 when now.Day > 20 => "Holiday travel period - expect higher prices and crowds",
            12 => "Holiday travel period - expect higher prices and crowds",
            1 when now.Day < 7 => "Holiday travel period - expect higher prices and crowds",
            3 => "Spring break travel season - moderate price increases",
            _ => ""
        };
    }

    public static string GetNearestMajorAirport(string? state)
    {
        return state?.ToUpper() switch
        {
            "FL" or "FLORIDA" => "MIA/TPA/MCO",
            "CA" or "CALIFORNIA" => "LAX/SFO/SAN",
            "TX" or "TEXAS" => "DFW/IAH/AUS",
            "NY" or "NEW YORK" => "JFK/LGA/EWR",
            "MA" or "MASSACHUSETTS" => "BOS",
            "MD" or "MARYLAND" => "BWI",
            "VA" or "VIRGINIA" => "DCA/IAD",
            "NC" or "NORTH CAROLINA" => "CLT/RDU",
            "SC" or "SOUTH CAROLINA" => "CHS",
            "GA" or "GEORGIA" => "ATL",
            "WA" or "WASHINGTON" => "SEA",
            "OR" or "OREGON" => "PDX",
            "CT" or "CONNECTICUT" => "BDL",
            "RI" or "RHODE ISLAND" => "PVD",
            "ME" or "MAINE" => "PWM",
            "NH" or "NEW HAMPSHIRE" => "MHT",
            "NJ" or "NEW JERSEY" => "EWR",
            "LA" or "LOUISIANA" => "MSY",
            "AL" or "ALABAMA" => "BHM",
            "MS" or "MISSISSIPPI" => "JAN",
            "DE" or "DELAWARE" => "PHL",
            "HI" or "HAWAII" => "HNL",
            "AK" or "ALASKA" => "ANC",
            _ => "Regional Airport"
        };
    }

    public static string BuildLocationString(string? city, string? state)
    {
        if (!string.IsNullOrEmpty(city) && !string.IsNullOrEmpty(state))
            return $"{city}, {state}";
        if (!string.IsNullOrEmpty(city))
            return city;
        if (!string.IsNullOrEmpty(state))
            return state;
        return string.Empty;
    }
}
