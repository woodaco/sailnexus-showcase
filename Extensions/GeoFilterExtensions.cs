using SailNexus.Models.Listings;

namespace SailNexus.Extensions;

public static class GeoFilterExtensions
{
    private const double EarthRadiusKm = 6371d;
    private const double MilesToKm = 1.60934d;

    /// <summary>
    /// Great-circle (haversine) distance in miles between two lat/long points.
    /// In-memory companion to the EF query filters below — used where a per-row
    /// distance value is needed rather than a SQL radius predicate.
    /// </summary>
    public static double DistanceMiles(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = (lat2 - lat1) * Math.PI / 180d;
        var dLon = (lon2 - lon1) * Math.PI / 180d;
        var a = Math.Sin(dLat / 2d) * Math.Sin(dLat / 2d)
                + Math.Cos(lat1 * Math.PI / 180d) * Math.Cos(lat2 * Math.PI / 180d)
                  * Math.Sin(dLon / 2d) * Math.Sin(dLon / 2d);
        var c = 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1d - a));
        return EarthRadiusKm * c / MilesToKm;
    }

    public static IQueryable<BoatListing> WhereWithinRadiusMiles(
        this IQueryable<BoatListing> source,
        double? latitude,
        double? longitude,
        int? maxDistanceMiles)
    {
        if (latitude is null || longitude is null || maxDistanceMiles is null) return source;
        return source.WhereWithinRadiusKm(latitude, longitude, (int)Math.Round(maxDistanceMiles.Value * MilesToKm));
    }

    public static IQueryable<BoatListing> WhereWithinRadiusKm(
        this IQueryable<BoatListing> source,
        double? latitude,
        double? longitude,
        int? maxDistanceKm)
    {
        if (latitude is null || longitude is null || maxDistanceKm is null) return source;

        var lat = latitude.Value;
        var lon = longitude.Value;
        var distanceKm = (double)maxDistanceKm.Value;

        return source
            .Where(b => b.Latitude.HasValue && b.Longitude.HasValue)
            .Where(b =>
                EarthRadiusKm * Math.Acos(
                    Math.Cos(Math.PI * lat / 180d) *
                    Math.Cos(Math.PI * (double)b.Latitude!.Value / 180d) *
                    Math.Cos(Math.PI * (double)b.Longitude!.Value / 180d - Math.PI * lon / 180d) +
                    Math.Sin(Math.PI * lat / 180d) *
                    Math.Sin(Math.PI * (double)b.Latitude!.Value / 180d)
                ) <= distanceKm);
    }

    public static IQueryable<BoatListing> WhereInBoundingBox(
        this IQueryable<BoatListing> source,
        double? north,
        double? south,
        double? east,
        double? west)
    {
        if (north is null || south is null || east is null || west is null) return source;

        var s = (decimal)south.Value;
        var n = (decimal)north.Value;
        var w = (decimal)west.Value;
        var e = (decimal)east.Value;

        if (e >= w)
        {
            return source.Where(b =>
                b.Latitude.HasValue && b.Longitude.HasValue &&
                b.Latitude >= s && b.Latitude <= n &&
                b.Longitude >= w && b.Longitude <= e);
        }

        return source.Where(b =>
            b.Latitude.HasValue && b.Longitude.HasValue &&
            b.Latitude >= s && b.Latitude <= n &&
            (b.Longitude >= w || b.Longitude <= e));
    }
}
