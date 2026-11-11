using SailNexus.DTOs.Location;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure business logic engine for geospatial calculations.
/// Following IDesign methodology: Engines contain NO I/O operations.
/// All data is passed in as parameters from the Manager layer.
/// </summary>
public interface IGeoSpatialEngine
{
    /// <summary>
    /// Calculate distance between two geographic points using Haversine formula.
    /// Pure calculation - no I/O.
    /// </summary>
    double CalculateDistance(double lat1, double lon1, double lat2, double lon2);

    /// <summary>
    /// Get geographic bounds for a given center point and radius.
    /// Pure calculation - no I/O.
    /// </summary>
    GeographicBounds GetBounds(double centerLat, double centerLon, double radiusMiles);

    /// <summary>
    /// Check if a point is within bounds.
    /// Pure calculation - no I/O.
    /// </summary>
    bool IsWithinBounds(double lat, double lon, GeographicBounds bounds);

    /// <summary>
    /// Filter and process pre-fetched listings to find nearby locations with boat counts.
    /// Manager fetches the data, Engine does pure processing.
    /// </summary>
    List<NearbyLocation> FilterNearbyLocations(
        List<BoatListing> listings,
        double centerLat,
        double centerLon,
        double radiusMiles);

    /// <summary>
    /// Filter pre-fetched boats by distance from center point.
    /// Manager fetches the data, Engine does pure filtering and distance calculation.
    /// </summary>
    List<BoatListing> FilterNearbyBoats(
        List<BoatListing> listings,
        double centerLat,
        double centerLon,
        double radiusMiles);

    /// <summary>
    /// Optimize the visit order for multiple coordinates using nearest-neighbor heuristic.
    /// Returns the optimal order of indices to visit from the starting point.
    /// Pure calculation - no I/O.
    /// </summary>
    /// <param name="startLat">Starting point latitude</param>
    /// <param name="startLon">Starting point longitude</param>
    /// <param name="coordinates">List of (latitude, longitude) pairs to visit</param>
    /// <param name="returnToStart">Whether to return to the starting point</param>
    /// <returns>Optimized route with ordered indices and total distance</returns>
    OptimizedRouteResult OptimizeRoute(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        bool returnToStart = true);
}

/// <summary>
/// Result of route optimization calculation
/// </summary>
public class OptimizedRouteResult
{
    /// <summary>
    /// Ordered list of coordinate indices representing the optimal visit order
    /// </summary>
    public List<int> OptimizedOrder { get; set; } = new();

    /// <summary>
    /// Total distance of the optimized route in miles
    /// </summary>
    public double TotalDistance { get; set; }

    /// <summary>
    /// Distance for each segment (from start to first, between stops, and optionally back to start)
    /// </summary>
    public List<double> SegmentDistances { get; set; } = new();

    /// <summary>
    /// Cumulative distance at each stop
    /// </summary>
    public List<double> CumulativeDistances { get; set; } = new();

    /// <summary>
    /// Whether the route returns to the starting point
    /// </summary>
    public bool ReturnsToStart { get; set; }

    /// <summary>
    /// Percentage improvement over unoptimized route
    /// </summary>
    public double ImprovementPercent { get; set; }
}