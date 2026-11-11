using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;

namespace SailNexus.Services.Location;

/// <summary>
/// Builds a single-boat travel analysis (driving / flying / shipping cost
/// estimates + recommendation) from a user origin to a boat's resolved
/// location. Replaces the TravelAnalysis partial of the old
/// LocationIntelligenceService god-class (T-0688). Shared travel-cost
/// arithmetic now lives in <see cref="LocationTravelCostCalculator"/>.
/// </summary>
public class TravelAnalysisService : ITravelAnalysisService
{
    private readonly SailboatNexusContext _context;
    private readonly IGeoSpatialEngine _geoEngine;

    public TravelAnalysisService(
        SailboatNexusContext context,
        IGeoSpatialEngine geoEngine)
    {
        _context = context;
        _geoEngine = geoEngine;
    }

    public async Task<TravelAnalysisDto> GetTravelAnalysisAsync(
        int boatId,
        double? userLatitude,
        double? userLongitude,
        string? userId = null)
    {
        var boat = await _context.BoatListings
            .Where(b => b.Id == boatId)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Make,
                b.Model,
                b.Year,
                b.Location,
                b.City,
                b.State,
                b.Country,
                b.Latitude,
                b.Longitude,
                b.LengthOverall
            })
            .FirstOrDefaultAsync();

        if (boat == null)
        {
            throw new ArgumentException($"Boat listing {boatId} not found");
        }

        double fromLat = userLatitude ?? 40.7128; // Default to NYC if no location
        double fromLon = userLongitude ?? -74.0060;

        if (!userLatitude.HasValue || !userLongitude.HasValue)
        {
            // Try to get from user preferences
            if (int.TryParse(userId, out var userIdInt))
            {
                var userPrefs = await _context.UserLocationPreferences
                    .Where(u => u.UserId == userIdInt)
                    .Select(u => new { u.HomeLatitude, u.HomeLongitude })
                    .FirstOrDefaultAsync();

                if (userPrefs?.HomeLatitude.HasValue == true && userPrefs?.HomeLongitude.HasValue == true)
                {
                    fromLat = (double)userPrefs.HomeLatitude.Value;
                    fromLon = (double)userPrefs.HomeLongitude.Value;
                }
            }
        }

        bool hasBoatCoordinates = boat.Latitude.HasValue && boat.Longitude.HasValue &&
                                  boat.Latitude.Value != 0 && boat.Longitude.Value != 0;

        double toLat = hasBoatCoordinates ? (double)boat.Latitude!.Value : 0;
        double toLon = hasBoatCoordinates ? (double)boat.Longitude!.Value : 0;

        var location = boat.City ?? "";
        if (!string.IsNullOrEmpty(boat.State))
        {
            location = string.IsNullOrEmpty(location) ? boat.State : $"{location}, {boat.State}";
        }
        if (!string.IsNullOrEmpty(boat.Country) && string.IsNullOrEmpty(boat.State))
        {
            location = string.IsNullOrEmpty(location) ? boat.Country : $"{location}, {boat.Country}";
        }

        var boatTitle = $"{boat.Year} {boat.Make} {boat.Model}".Trim();
        if (string.IsNullOrEmpty(boatTitle)) boatTitle = boat.Title ?? "Unknown Boat";

        // If boat doesn't have valid coordinates, return a response indicating location is unavailable
        if (!hasBoatCoordinates)
        {
            return new TravelAnalysisDto
            {
                BoatListingId = boatId,
                BoatTitle = boatTitle,
                Location = !string.IsNullOrEmpty(location) ? location : "Location not specified",
                Distance = 0,
                RecommendedMethod = "Unknown",
                RecommendedCost = 0,
                RecommendationReason = "Unable to calculate travel costs - boat's exact location is not available.",
                LogisticsNotes = new List<string>
                {
                    "Contact the seller to confirm the boat's location",
                    !string.IsNullOrEmpty(location) ? $"Listed location: {location}" : "No location information provided"
                },
                TravelTips = new List<string>
                {
                    "Request exact marina or yard location from the seller",
                    "Ask for coordinates or address before planning your trip"
                }
            };
        }

        var distance = _geoEngine.CalculateDistance(fromLat, fromLon, toLat, toLon);

        var result = new TravelAnalysisDto
        {
            BoatListingId = boatId,
            BoatTitle = boatTitle,
            Location = location,
            Distance = distance
        };

        LocationTravelCostCalculator.BuildTravelCostEstimate(
            result,
            distance,
            nearestAirport: LocationTravelCostCalculator.GetNearestMajorAirport(boat.State));

        var boatLength = boat.LengthOverall ?? 30;
        var shippingCostPerMile = boatLength > 40 ? 4.50m : boatLength > 30 ? 3.50m : 2.50m;
        var baseCost = boatLength > 40 ? 800m : boatLength > 30 ? 500m : 300m;
        var overlandCost = baseCost + (decimal)distance * shippingCostPerMile;

        result.BoatShippingCosts = new ShippingCostDto
        {
            OverlandCost = overlandCost,
            Distance = distance,
            RecommendedMethod = "Overland Transport",
            EstimatedDays = (int)Math.Ceiling(distance / 400) + 1,
            Requirements = new List<string>
            {
                "Boat must be trailerable or require special transport",
                "Mast may need to be stepped down",
                "Confirm boat weight and beam for transport"
            },
            Considerations = new List<string>
            {
                $"Estimated {(int)Math.Ceiling(distance / 400) + 1} days for transport",
                "Insurance coverage during transport recommended",
                "Inspection before and after transport advised"
            }
        };

        // Determine recommendation
        var drivingCost = result.DrivingOption.TotalCost;
        var flyingCost = result.FlightOption?.TotalCost ?? decimal.MaxValue;

        if (distance < 150)
        {
            result.RecommendedMethod = "Driving";
            result.RecommendedCost = drivingCost;
            result.RecommendationReason = "Short distance makes driving the most convenient option";
        }
        else if (distance < 400)
        {
            result.RecommendedMethod = "Driving";
            result.RecommendedCost = drivingCost;
            result.RecommendationReason = "Moderate distance - driving is cost-effective and allows flexibility";
        }
        else if (flyingCost < drivingCost * 0.8m)
        {
            result.RecommendedMethod = "Flying";
            result.RecommendedCost = flyingCost;
            result.RecommendationReason = "Long distance makes flying more time and cost efficient";
        }
        else
        {
            result.RecommendedMethod = "Flying";
            result.RecommendedCost = flyingCost;
            result.RecommendationReason = "Long distance - flying saves significant travel time";
        }

        var drivingTimeHours = result.DrivingOption!.EstimatedTimeHours;
        result.LogisticsNotes = new List<string>
        {
            $"Total distance: {distance:N0} miles",
            $"Driving time: approximately {drivingTimeHours:N1} hours"
        };

        if (result.DrivingOption.RequiresOvernight)
        {
            result.LogisticsNotes.Add($"Overnight stay recommended ({result.DrivingOption.OvernightNights} night(s))");
        }

        if (distance < 100)
            result.LogisticsNotes.Add("Short drive - easy day trip for inspection");
        else if (distance < 300)
            result.LogisticsNotes.Add("Moderate drive - plan for breaks and possible overnight");
        else if (distance < 600)
            result.LogisticsNotes.Add("Long drive - consider flying or plan 2-day trip");
        else
            result.LogisticsNotes.Add("Long distance - flying strongly recommended");

        var seasonNote = LocationTravelCostCalculator.GetSeasonalNote();
        if (!string.IsNullOrEmpty(seasonNote))
            result.LogisticsNotes.Add(seasonNote);

        result.TravelTips = new List<string>
        {
            "Schedule the inspection during daylight hours for best visibility",
            "Bring a flashlight, camera, and notepad for thorough documentation",
            "Consider hiring a marine surveyor for professional assessment"
        };

        if (result.RecommendedMethod == "Flying")
        {
            result.TravelTips.Add("Book flights early for best rates. Consider rental car at destination.");
        }
        else
        {
            result.TravelTips.Add("Plan rest stops every 2-3 hours. Check weather conditions before departure.");
        }

        if (distance > 500)
        {
            result.TravelTips.Add("For long trips, consider spending an extra day for sea trial");
        }

        return result;
    }
}
