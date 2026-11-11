using SailNexus.DTOs.Location;

namespace SailNexus.Services.Location;
public interface IGeocodingService
{
    /// <summary>
    /// Geocode an address (city, state, country) to latitude/longitude coordinates.
    /// </summary>
    /// <param name="city">City name</param>
    /// <param name="state">State/province name or code</param>
    /// <param name="country">Country name (defaults to "USA")</param>
    /// <returns>Geocoding result with coordinates, or null if geocoding failed</returns>
    Task<GeocodingResult?> GeocodeAddressAsync(string? city, string? state, string? country = "USA");

    /// <summary>
    /// Geocode a free-form address string to coordinates.
    /// </summary>
    /// <param name="address">Full address string (e.g., "San Francisco, CA, USA")</param>
    /// <returns>Geocoding result with coordinates, or null if geocoding failed</returns>
    Task<GeocodingResult?> GeocodeAddressAsync(string address);

    /// <summary>
    /// Reverse geocode coordinates to an address.
    /// </summary>
    /// <param name="latitude">Latitude coordinate</param>
    /// <param name="longitude">Longitude coordinate</param>
    /// <returns>Reverse geocoding result with address components, or null if failed</returns>
    Task<ReverseGeocodingResult?> ReverseGeocodeAsync(decimal latitude, decimal longitude);

    /// <summary>
    /// Geocode multiple addresses in batch (respects rate limiting).
    /// </summary>
    /// <param name="addresses">Collection of addresses to geocode</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Dictionary mapping input address to geocoding result (null if failed)</returns>
    Task<Dictionary<string, GeocodingResult?>> GeocodeBatchAsync(
        IEnumerable<(string? City, string? State, string? Country)> addresses,
        CancellationToken cancellationToken = default);
}
