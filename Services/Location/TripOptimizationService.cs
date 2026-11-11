using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Location;

/// <summary>
/// Optimizes a multi-boat trip route and calculates costs. Replaces the
/// TripOptimization partial of the old LocationIntelligenceService god-class
/// (T-0688).
/// </summary>
public class TripOptimizationService : ITripOptimizationService
{
    private readonly IGeoSpatialEngine _geoEngine;

    public TripOptimizationService(IGeoSpatialEngine geoEngine)
    {
        _geoEngine = geoEngine;
    }

    public TripOptimizationDto OptimizeTrip(
        List<BoatListing> boats,
        double startLat,
        double startLon,
        string startLocation,
        bool returnToStart,
        DateTime? tripDate,
        int travelers,
        string preferredMethod,
        decimal? budget)
    {
        var result = new TripOptimizationDto
        {
            StartingPoint = startLocation,
            StartLatitude = startLat,
            StartLongitude = startLon,
            ReturnsToStart = returnToStart,
            BoatCount = boats.Count
        };

        if (boats.Count == 0)
        {
            result.IsSuccess = false;
            result.ErrorMessage = "No boats selected for the trip";
            return result;
        }

        var validBoats = boats.Where(b => b.Latitude.HasValue && b.Longitude.HasValue &&
                                          b.Latitude.Value != 0 && b.Longitude.Value != 0).ToList();

        if (validBoats.Count == 0)
        {
            result.IsSuccess = false;
            result.ErrorMessage = "None of the selected boats have valid location coordinates";
            return result;
        }

        if (validBoats.Count < boats.Count)
        {
            result.Warnings.Add($"{boats.Count - validBoats.Count} boat(s) excluded due to missing location data");
        }

        var coordinates = validBoats.Select(b => (
            lat: (double)b.Latitude!.Value,
            lon: (double)b.Longitude!.Value,
            id: b.Id
        )).ToList();

        // Optimize the route using GeoSpatialEngine
        var optimizedRoute = _geoEngine.OptimizeRoute(startLat, startLon, coordinates, returnToStart);

        var boatLookup = validBoats.ToDictionary(b => b.Id);
        double cumulativeDistance = 0;
        double cumulativeDrivingTime = 0;
        decimal cumulativeCost = 0;

        var seasonalMultiplier = LocationTravelCostCalculator.GetSeasonalMultiplier(tripDate);

        for (int i = 0; i < optimizedRoute.OptimizedOrder.Count; i++)
        {
            var boatId = optimizedRoute.OptimizedOrder[i];
            var boat = boatLookup[boatId];
            var segmentDistance = optimizedRoute.SegmentDistances[i];
            var drivingTime = segmentDistance / 55.0; // 55 mph average

            cumulativeDistance += segmentDistance;
            cumulativeDrivingTime += drivingTime;

            var segmentCost = CalculateSegmentCost(segmentDistance, seasonalMultiplier);
            cumulativeCost += segmentCost;

            var boatTitle = $"{boat.Year} {boat.Make} {boat.Model}".Trim();
            if (string.IsNullOrEmpty(boatTitle)) boatTitle = boat.Title ?? "Unknown Boat";

            var location = LocationTravelCostCalculator.BuildLocationString(boat.City, boat.State);

            var stop = new TripStopDto
            {
                StopNumber = i + 1,
                BoatListingId = boat.Id,
                BoatTitle = boatTitle,
                BoatPrice = boat.Price,
                BoatImageUrl = boat.MainImageUrl,
                Location = !string.IsNullOrEmpty(location) ? location : boat.Location ?? "Unknown",
                City = boat.City,
                State = boat.State,
                Latitude = (double)boat.Latitude!.Value,
                Longitude = (double)boat.Longitude!.Value,
                DistanceFromPrevious = segmentDistance,
                CumulativeDistance = cumulativeDistance,
                DrivingTimeFromPrevious = drivingTime,
                CumulativeDrivingTime = cumulativeDrivingTime,
                TravelCostFromPrevious = segmentCost,
                CumulativeTravelCost = cumulativeCost,
                RecommendedTimeAtStop = 2.0 // 2 hours for boat inspection
            };

            if (segmentDistance > 400)
            {
                stop.Notes.Add("Long drive - consider staying overnight before this stop");
            }
            else if (segmentDistance < 50)
            {
                stop.Notes.Add("Short drive - easy to combine with nearby stops");
            }

            result.Stops.Add(stop);
        }

        double prevLat = startLat;
        double prevLon = startLon;
        string prevLocation = startLocation;

        for (int i = 0; i < result.Stops.Count; i++)
        {
            var stop = result.Stops[i];
            var segmentDistance = optimizedRoute.SegmentDistances[i];
            var drivingTime = segmentDistance / 55.0;

            var segment = new OptimizedRouteSegmentDto
            {
                SegmentNumber = i + 1,
                FromLocation = prevLocation,
                FromLatitude = prevLat,
                FromLongitude = prevLon,
                ToLocation = stop.Location,
                ToLatitude = stop.Latitude,
                ToLongitude = stop.Longitude,
                Distance = segmentDistance,
                DrivingTimeHours = drivingTime,
                RecommendedMethod = segmentDistance > 500 ? "Flying" : "Driving",
                EstimatedCost = stop.TravelCostFromPrevious,
                RequiresOvernight = drivingTime > 6
            };

            if (segment.RequiresOvernight)
            {
                segment.Notes.Add("Overnight stay recommended for this segment");
            }

            result.Segments.Add(segment);

            prevLat = stop.Latitude;
            prevLon = stop.Longitude;
            prevLocation = stop.Location;
        }

        if (returnToStart && result.Stops.Count > 0 && optimizedRoute.SegmentDistances.Count > result.Stops.Count)
        {
            var returnDistance = optimizedRoute.SegmentDistances[^1];
            var returnSegment = new OptimizedRouteSegmentDto
            {
                SegmentNumber = result.Segments.Count + 1,
                FromLocation = result.Stops[^1].Location,
                FromLatitude = result.Stops[^1].Latitude,
                FromLongitude = result.Stops[^1].Longitude,
                ToLocation = startLocation,
                ToLatitude = startLat,
                ToLongitude = startLon,
                Distance = returnDistance,
                DrivingTimeHours = returnDistance / 55.0,
                RecommendedMethod = returnDistance > 500 ? "Flying" : "Driving",
                EstimatedCost = CalculateSegmentCost(returnDistance, seasonalMultiplier),
                RequiresOvernight = returnDistance / 55.0 > 6
            };
            returnSegment.Notes.Add("Return trip to starting point");
            result.Segments.Add(returnSegment);
        }

        var totalDistance = optimizedRoute.TotalDistance;
        var totalDrivingTime = totalDistance / 55.0;
        var overnightStays = (int)Math.Ceiling(totalDrivingTime / 8.0) + result.Stops.Count - 1; // One night per 8 hours + nights between stops
        if (overnightStays < 0) overnightStays = 0;

        var fuelCost = (decimal)(totalDistance * 0.22);
        var tollCost = (decimal)(totalDistance * 0.02);
        var foodCost = (decimal)(Math.Floor(totalDrivingTime / 4) * 15 * travelers);
        var hotelCost = overnightStays * 130m * seasonalMultiplier * (travelers > 2 ? 1.5m : 1.0m);
        var totalTravelCost = (fuelCost + tollCost + foodCost + hotelCost);

        var tripDays = Math.Max(1, (int)Math.Ceiling((totalDrivingTime + result.Stops.Count * 2) / 10)); // 10 hours active per day

        result.Summary = new TripSummaryDto
        {
            TotalDistance = totalDistance,
            TotalDrivingTime = totalDrivingTime,
            TotalTravelCost = totalTravelCost,
            OvernightStays = overnightStays,
            HotelCost = hotelCost,
            FuelCost = fuelCost,
            FoodCost = foodCost,
            TollCost = tollCost,
            TripDays = tripDays,
            TotalBoatValue = validBoats.Sum(b => b.Price),
            CostPerBoat = validBoats.Count > 0 ? totalTravelCost / validBoats.Count : 0
        };

        result.DrivingDetails = new TripDrivingDetailsDto
        {
            TotalMiles = totalDistance,
            TotalDrivingHours = totalDrivingTime,
            FuelCost = fuelCost,
            TollCost = tollCost,
            FoodCost = foodCost,
            HotelCost = hotelCost,
            TotalCost = totalTravelCost,
            OvernightStays = overnightStays,
            TripDays = tripDays,
            Pros = new List<string>
            {
                "Flexibility to adjust schedule",
                "No luggage restrictions",
                "Can carry inspection tools easily",
                "No car rental needed at destination"
            },
            Cons = new List<string>()
        };

        if (totalDrivingTime > 20)
        {
            result.DrivingDetails.Cons.Add("Very long total driving time");
        }
        if (totalDistance > 1000)
        {
            result.DrivingDetails.Cons.Add("High mileage may cause vehicle wear");
        }

        // Build flying details (estimate for longest segment)
        var flightCost = LocationTravelCostCalculator.CalculateTieredFlightCost(totalDistance / 2) * 2 * seasonalMultiplier; // Round trip flight estimate
        var carRentalDays = tripDays;
        var carRentalCost = carRentalDays * 85m * seasonalMultiplier;
        var flyingHotelCost = (tripDays - 1) * 130m * seasonalMultiplier;
        var flyingTotalCost = flightCost + carRentalCost + flyingHotelCost + foodCost;

        result.FlyingDetails = new TripFlyingDetailsDto
        {
            FlightCost = flightCost,
            CarRentalDays = carRentalDays,
            CarRentalCost = carRentalCost,
            HotelCost = flyingHotelCost,
            TotalCost = flyingTotalCost,
            DepartureAirport = "Your nearest airport",
            ArrivalAirport = LocationTravelCostCalculator.GetNearestMajorAirport(result.Stops.FirstOrDefault()?.State),
            TripDays = tripDays,
            Pros = new List<string>
            {
                "Faster travel time",
                "Less physical fatigue",
                "More time for inspections"
            },
            Cons = new List<string>
            {
                "Need to rent a car at destination",
                "Luggage and tool restrictions",
                "Less scheduling flexibility"
            }
        };

        // Cost comparison
        result.CostComparison = new TripCostComparisonDto
        {
            DrivingTotalCost = totalTravelCost,
            FlyingTotalCost = flyingTotalCost,
            CostDifference = flyingTotalCost - totalTravelCost,
            TimeDifferenceHours = totalDrivingTime - (tripDays * 2), // Flying saves driving time but adds airport time
            CheaperMethod = totalTravelCost <= flyingTotalCost ? "Driving" : "Flying",
            FasterMethod = totalDrivingTime > tripDays * 3 ? "Flying" : "Driving"
        };

        // Determine recommendation
        if (preferredMethod == "Driving" || (preferredMethod == "Auto" && totalDistance < 800))
        {
            result.RecommendedMethod = "Driving";
            result.RecommendedCost = totalTravelCost;
            result.RecommendationReason = totalDistance < 800
                ? "Driving is cost-effective and convenient for this trip distance"
                : "Driving per your preference, though flying may save time";
        }
        else if (preferredMethod == "Flying" || (preferredMethod == "Auto" && totalDistance >= 800))
        {
            result.RecommendedMethod = "Flying";
            result.RecommendedCost = flyingTotalCost;
            result.RecommendationReason = totalDistance >= 800
                ? "Flying is recommended due to the long total distance"
                : "Flying per your preference";
        }
        else
        {
            result.RecommendedMethod = result.CostComparison.CheaperMethod;
            result.RecommendedCost = result.RecommendedMethod == "Driving" ? totalTravelCost : flyingTotalCost;
            result.RecommendationReason = $"{result.RecommendedMethod} is the most cost-effective option for this trip";
        }

        result.CostComparison.RecommendationSummary =
            $"Driving: ${totalTravelCost:N0} ({totalDrivingTime:N1} hrs driving). " +
            $"Flying: ${flyingTotalCost:N0} ({tripDays} days). " +
            $"Recommended: {result.RecommendedMethod}";

        // Logistics notes
        result.LogisticsNotes.Add($"Total optimized route: {totalDistance:N0} miles");
        result.LogisticsNotes.Add($"Estimated {tripDays} day trip with {overnightStays} overnight stay(s)");

        if (optimizedRoute.ImprovementPercent > 5)
        {
            result.LogisticsNotes.Add($"Route optimization saved {optimizedRoute.ImprovementPercent:N0}% vs original order");
        }

        // Budget comparison
        if (budget.HasValue)
        {
            if (result.RecommendedCost <= budget.Value)
            {
                result.LogisticsNotes.Add($"Trip is within your ${budget:N0} budget");
            }
            else
            {
                result.Warnings.Add($"Trip exceeds budget by ${(result.RecommendedCost - budget.Value):N0}");
            }
        }

        // Seasonal note
        var seasonNote = LocationTravelCostCalculator.GetSeasonalNote();
        if (!string.IsNullOrEmpty(seasonNote))
        {
            result.LogisticsNotes.Add(seasonNote);
        }

        // Travel tips
        result.TravelTips.Add("Schedule boat inspections during daylight hours");
        result.TravelTips.Add("Allow 2-3 hours per boat for thorough inspection");
        result.TravelTips.Add("Bring a flashlight, camera, and notepad for documentation");
        result.TravelTips.Add("Consider hiring a marine surveyor for serious purchase candidates");

        if (result.Stops.Count > 3)
        {
            result.TravelTips.Add("With multiple boats, prioritize your top choices for more thorough inspections");
        }

        if (totalDrivingTime > 15)
        {
            result.TravelTips.Add("Plan rest stops every 2-3 hours to stay alert");
        }

        return result;
    }

    private static decimal CalculateSegmentCost(double distance, decimal seasonalMultiplier)
    {
        var fuelCost = (decimal)(distance * 0.22);
        var tollCost = (decimal)(distance * 0.02);
        var drivingTime = distance / 55.0;
        var foodCost = (decimal)(Math.Floor(drivingTime / 4) * 15);

        var hotelCost = drivingTime > 6 ? 130m * seasonalMultiplier : 0;

        return fuelCost + tollCost + foodCost + hotelCost;
    }
}
