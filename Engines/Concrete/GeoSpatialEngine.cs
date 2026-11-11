using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Concrete;

public class GeoSpatialEngine : IGeoSpatialEngine
{
    private const double EarthRadiusMiles = 3959;
    private const double DegreesToRadians = Math.PI / 180;
    private const double RadiansToDegrees = 180 / Math.PI;
    private const string DefaultLocationType = "city";
    private const int MinCoordinatesForTwoOpt = 3;
    private const double PercentMultiplier = 100;
    private const int RoundTripMultiplier = 2;

    /// <summary>Haversine distance in miles.</summary>
    public double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return EarthRadiusMiles * c; // Distance in miles
    }

    /// <summary>
    /// Get geographic bounds for a given center point and radius.
    /// Pure calculation - no I/O.
    /// </summary>
    public GeographicBounds GetBounds(double centerLat, double centerLon, double radiusMiles)
    {
        // Convert radius to radians
        var radiusRadians = radiusMiles / EarthRadiusMiles;

        // Calculate latitude bounds
        var northLat = centerLat + (radiusRadians * RadiansToDegrees);
        var southLat = centerLat - (radiusRadians * RadiansToDegrees);

        // Calculate longitude bounds (accounting for latitude)
        var deltaLon = Math.Asin(Math.Sin(radiusRadians) / Math.Cos(centerLat * DegreesToRadians)) * RadiansToDegrees;
        var eastLon = centerLon + deltaLon;
        var westLon = centerLon - deltaLon;

        return new GeographicBounds
        {
            NorthLat = northLat,
            SouthLat = southLat,
            EastLon = eastLon,
            WestLon = westLon
        };
    }

    /// <summary>
    /// Check if a point is within bounds.
    /// Pure calculation - no I/O.
    /// </summary>
    public bool IsWithinBounds(double lat, double lon, GeographicBounds bounds)
    {
        return lat >= bounds.SouthLat && lat <= bounds.NorthLat &&
               lon >= bounds.WestLon && lon <= bounds.EastLon;
    }

    /// <summary>
    /// Filter and process pre-fetched listings to find nearby locations with boat counts.
    /// Manager fetches the data, Engine does pure processing.
    /// </summary>
    public List<NearbyLocation> FilterNearbyLocations(
        List<BoatListing> listings,
        double centerLat,
        double centerLon,
        double radiusMiles)
    {
        var bounds = GetBounds(centerLat, centerLon, radiusMiles);

        // Group by location and filter within bounds
        var groupedLocations = listings
            .Where(b => b.IsActive &&
                        b.Latitude.HasValue && b.Longitude.HasValue &&
                        IsWithinBounds((double)b.Latitude.Value, (double)b.Longitude.Value, bounds))
            .GroupBy(b => new { b.City, b.State, b.Country, b.Latitude, b.Longitude })
            .Select(g => new
            {
                Name = g.Key.City + (string.IsNullOrEmpty(g.Key.State) ? "" : ", " + g.Key.State),
                Latitude = g.Key.Latitude!.Value,
                Longitude = g.Key.Longitude!.Value,
                BoatCount = g.Count()
            })
            .ToList();

        var nearbyLocations = new List<NearbyLocation>();

        foreach (var location in groupedLocations)
        {
            var distance = CalculateDistance(centerLat, centerLon, (double)location.Latitude, (double)location.Longitude);

            if (distance <= radiusMiles)
            {
                nearbyLocations.Add(new NearbyLocation
                {
                    Name = location.Name,
                    Type = DefaultLocationType,
                    Latitude = (double)location.Latitude,
                    Longitude = (double)location.Longitude,
                    Distance = distance,
                    BoatCount = location.BoatCount
                });
            }
        }

        return nearbyLocations.OrderBy(l => l.Distance).ToList();
    }

    /// <summary>
    /// Filter pre-fetched boats by distance from center point.
    /// Manager fetches the data, Engine does pure filtering and distance calculation.
    /// </summary>
    public List<BoatListing> FilterNearbyBoats(
        List<BoatListing> listings,
        double centerLat,
        double centerLon,
        double radiusMiles)
    {
        var nearbyWithDistance = new List<(BoatListing boat, double distance)>();

        foreach (var boat in listings.Where(b => b.IsActive && b.Latitude.HasValue && b.Longitude.HasValue))
        {
            var distance = CalculateDistance(centerLat, centerLon, (double)boat.Latitude!, (double)boat.Longitude!);
            if (distance <= radiusMiles)
                nearbyWithDistance.Add((boat, distance));
        }

        return nearbyWithDistance.OrderBy(x => x.distance).Select(x => x.boat).ToList();
    }

    /// <summary>
    /// Optimize the visit order for multiple coordinates using nearest-neighbor heuristic.
    /// This is an approximation algorithm for the Traveling Salesman Problem (TSP).
    /// Pure calculation - no I/O.
    /// </summary>
    public OptimizedRouteResult OptimizeRoute(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        bool returnToStart = true)
    {
        var result = new OptimizedRouteResult
        {
            ReturnsToStart = returnToStart
        };

        if (coordinates.Count == 0)
        {
            return result;
        }

        // Calculate unoptimized distance (original order) for comparison
        double unoptimizedDistance = CalculateUnoptimizedDistance(startLat, startLon, coordinates, returnToStart);

        // For single coordinate, no optimization needed
        if (coordinates.Count == 1)
        {
            var singleDistance = CalculateDistance(startLat, startLon, coordinates[0].lat, coordinates[0].lon);
            result.OptimizedOrder.Add(coordinates[0].id);
            result.SegmentDistances.Add(singleDistance);
            result.CumulativeDistances.Add(singleDistance);
            result.TotalDistance = returnToStart ? singleDistance * RoundTripMultiplier : singleDistance;

            if (returnToStart)
            {
                result.SegmentDistances.Add(singleDistance); // Return segment
            }

            return result;
        }

        // Nearest-neighbor heuristic for TSP
        var visited = new HashSet<int>();
        var orderedIndices = new List<int>();
        var segmentDistances = new List<double>();
        var cumulativeDistances = new List<double>();

        double currentLat = startLat;
        double currentLon = startLon;
        double totalDistance = 0;

        // Visit all coordinates
        while (visited.Count < coordinates.Count)
        {
            int nearestIndex = -1;
            double nearestDistance = double.MaxValue;

            // Find nearest unvisited coordinate
            for (int i = 0; i < coordinates.Count; i++)
            {
                if (visited.Contains(i))
                    continue;

                var distance = CalculateDistance(currentLat, currentLon, coordinates[i].lat, coordinates[i].lon);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestIndex = i;
                }
            }

            if (nearestIndex >= 0)
            {
                visited.Add(nearestIndex);
                orderedIndices.Add(nearestIndex);
                segmentDistances.Add(nearestDistance);
                totalDistance += nearestDistance;
                cumulativeDistances.Add(totalDistance);

                currentLat = coordinates[nearestIndex].lat;
                currentLon = coordinates[nearestIndex].lon;
            }
        }

        // Add return to start if requested
        if (returnToStart && orderedIndices.Count > 0)
        {
            var lastIndex = orderedIndices[^1];
            var returnDistance = CalculateDistance(coordinates[lastIndex].lat, coordinates[lastIndex].lon, startLat, startLon);
            segmentDistances.Add(returnDistance);
            totalDistance += returnDistance;
        }

        // Try 2-opt improvement for routes with 3+ stops
        if (coordinates.Count >= MinCoordinatesForTwoOpt)
        {
            var improved = TwoOptImprove(startLat, startLon, coordinates, orderedIndices, returnToStart);
            if (improved.totalDistance < totalDistance)
            {
                orderedIndices = improved.order;
                totalDistance = improved.totalDistance;

                // Recalculate segment and cumulative distances
                segmentDistances = RecalculateSegmentDistances(startLat, startLon, coordinates, orderedIndices, returnToStart);
                cumulativeDistances = CalculateCumulativeDistances(segmentDistances, returnToStart);
            }
        }

        // Map indices to IDs
        result.OptimizedOrder = orderedIndices.Select(i => coordinates[i].id).ToList();
        result.SegmentDistances = segmentDistances;
        result.CumulativeDistances = cumulativeDistances;
        result.TotalDistance = totalDistance;

        // Calculate improvement percentage
        if (unoptimizedDistance > 0)
        {
            result.ImprovementPercent = ((unoptimizedDistance - totalDistance) / unoptimizedDistance) * PercentMultiplier;
        }

        return result;
    }

    /// <summary>
    /// Calculate the total distance if visiting coordinates in their original order
    /// </summary>
    private double CalculateUnoptimizedDistance(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        bool returnToStart)
    {
        double distance = 0;
        double currentLat = startLat;
        double currentLon = startLon;

        for (int i = 0; i < coordinates.Count; i++)
        {
            distance += CalculateDistance(currentLat, currentLon, coordinates[i].lat, coordinates[i].lon);
            currentLat = coordinates[i].lat;
            currentLon = coordinates[i].lon;
        }

        if (returnToStart && coordinates.Count > 0)
        {
            distance += CalculateDistance(currentLat, currentLon, startLat, startLon);
        }

        return distance;
    }

    /// <summary>
    /// 2-opt improvement for TSP route
    /// Tries to improve the route by reversing segments
    /// </summary>
    private (List<int> order, double totalDistance) TwoOptImprove(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        List<int> initialOrder,
        bool returnToStart)
    {
        var bestOrder = new List<int>(initialOrder);
        var bestDistance = CalculateRouteDistance(startLat, startLon, coordinates, bestOrder, returnToStart);
        bool improved = true;

        while (improved)
        {
            improved = false;

            for (int i = 0; i < bestOrder.Count - 1; i++)
            {
                for (int j = i + 1; j < bestOrder.Count; j++)
                {
                    // Create new route by reversing segment between i and j
                    var newOrder = TwoOptSwap(bestOrder, i, j);
                    var newDistance = CalculateRouteDistance(startLat, startLon, coordinates, newOrder, returnToStart);

                    if (newDistance < bestDistance)
                    {
                        bestOrder = newOrder;
                        bestDistance = newDistance;
                        improved = true;
                    }
                }
            }
        }

        return (bestOrder, bestDistance);
    }

    /// <summary>
    /// Perform a 2-opt swap: reverse the segment between indices i and j
    /// </summary>
    private List<int> TwoOptSwap(List<int> route, int i, int j)
    {
        var newRoute = new List<int>();

        // Add cities 0 to i-1
        for (int k = 0; k < i; k++)
            newRoute.Add(route[k]);

        // Add cities i to j in reverse order
        for (int k = j; k >= i; k--)
            newRoute.Add(route[k]);

        // Add cities j+1 to end
        for (int k = j + 1; k < route.Count; k++)
            newRoute.Add(route[k]);

        return newRoute;
    }

    /// <summary>
    /// Calculate total route distance for a given order
    /// </summary>
    private double CalculateRouteDistance(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        List<int> order,
        bool returnToStart)
    {
        if (order.Count == 0) return 0;

        double distance = CalculateDistance(startLat, startLon, coordinates[order[0]].lat, coordinates[order[0]].lon);

        for (int i = 0; i < order.Count - 1; i++)
        {
            distance += CalculateDistance(
                coordinates[order[i]].lat, coordinates[order[i]].lon,
                coordinates[order[i + 1]].lat, coordinates[order[i + 1]].lon);
        }

        if (returnToStart)
        {
            var lastIdx = order[^1];
            distance += CalculateDistance(coordinates[lastIdx].lat, coordinates[lastIdx].lon, startLat, startLon);
        }

        return distance;
    }

    /// <summary>
    /// Recalculate segment distances after optimization
    /// </summary>
    private List<double> RecalculateSegmentDistances(
        double startLat,
        double startLon,
        List<(double lat, double lon, int id)> coordinates,
        List<int> order,
        bool returnToStart)
    {
        var distances = new List<double>();

        if (order.Count == 0) return distances;

        // First segment: start to first stop
        distances.Add(CalculateDistance(startLat, startLon, coordinates[order[0]].lat, coordinates[order[0]].lon));

        // Middle segments: between stops
        for (int i = 0; i < order.Count - 1; i++)
        {
            distances.Add(CalculateDistance(
                coordinates[order[i]].lat, coordinates[order[i]].lon,
                coordinates[order[i + 1]].lat, coordinates[order[i + 1]].lon));
        }

        // Return segment if applicable
        if (returnToStart)
        {
            var lastIdx = order[^1];
            distances.Add(CalculateDistance(coordinates[lastIdx].lat, coordinates[lastIdx].lon, startLat, startLon));
        }

        return distances;
    }

    /// <summary>
    /// Calculate cumulative distances from segment distances
    /// </summary>
    private List<double> CalculateCumulativeDistances(List<double> segmentDistances, bool returnToStart)
    {
        var cumulative = new List<double>();
        double total = 0;

        // Include all segments except the return segment for cumulative distances
        var segmentCount = returnToStart && segmentDistances.Count > 0
            ? segmentDistances.Count - 1
            : segmentDistances.Count;

        for (int i = 0; i < segmentCount; i++)
        {
            total += segmentDistances[i];
            cumulative.Add(total);
        }

        return cumulative;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * DegreesToRadians;
    }
}