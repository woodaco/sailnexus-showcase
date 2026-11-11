using SailNexus.DTOs.Location;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Location;

/// <summary>
/// Optimizes a multi-boat trip route and calculates costs. Split out of the
/// old ILocationIntelligenceService god-interface
/// (Services/Location/Sub/LocationIntelligenceService.TripOptimization.cs) by
/// T-0688.
/// </summary>
public interface ITripOptimizationService
{
    /// <summary>
    /// Optimize a multi-boat trip route and calculate costs.
    /// </summary>
    /// <param name="boats">List of boats to visit (pre-fetched by manager)</param>
    /// <param name="startLat">Starting latitude</param>
    /// <param name="startLon">Starting longitude</param>
    /// <param name="startLocation">Starting location name for display</param>
    /// <param name="returnToStart">Whether to return to starting point</param>
    /// <param name="tripDate">Planned trip date (affects seasonal pricing)</param>
    /// <param name="travelers">Number of travelers</param>
    /// <param name="preferredMethod">Preferred travel method</param>
    /// <param name="budget">Optional budget for recommendations</param>
    TripOptimizationDto OptimizeTrip(
        List<BoatListing> boats,
        double startLat,
        double startLon,
        string startLocation,
        bool returnToStart,
        DateTime? tripDate,
        int travelers,
        string preferredMethod,
        decimal? budget);
}
