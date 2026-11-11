namespace SailNexus.DTOs.Location;

/// <summary>
/// Result of a geocoding operation (address to coordinates)
/// </summary>
public class GeocodingResult
{
    /// <summary>
    /// Latitude coordinate
    /// </summary>
    public decimal Latitude { get; set; }

    /// <summary>
    /// Longitude coordinate
    /// </summary>
    public decimal Longitude { get; set; }

    /// <summary>
    /// Formatted display name from the geocoding service
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Confidence level (0-100) of the geocoding result
    /// </summary>
    public int Confidence { get; set; }

    /// <summary>
    /// Type of place (city, town, village, etc.)
    /// </summary>
    public string? PlaceType { get; set; }

    /// <summary>
    /// Bounding box [south, north, west, east]
    /// </summary>
    public decimal[]? BoundingBox { get; set; }

    /// <summary>
    /// OSM Place ID for reference
    /// </summary>
    public long? PlaceId { get; set; }
}

/// <summary>
/// Result of a reverse geocoding operation (coordinates to address)
/// </summary>
public class ReverseGeocodingResult
{
    /// <summary>
    /// City or locality name
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// State or province name
    /// </summary>
    public string? State { get; set; }

    /// <summary>
    /// State/province code (e.g., "CA", "FL")
    /// </summary>
    public string? StateCode { get; set; }

    /// <summary>
    /// Country name
    /// </summary>
    public string? Country { get; set; }

    /// <summary>
    /// Country code (e.g., "US", "CA")
    /// </summary>
    public string? CountryCode { get; set; }

    /// <summary>
    /// Postal/ZIP code
    /// </summary>
    public string? PostalCode { get; set; }

    /// <summary>
    /// Street address if available
    /// </summary>
    public string? Street { get; set; }

    /// <summary>
    /// Fully formatted address
    /// </summary>
    public string? FormattedAddress { get; set; }

    /// <summary>
    /// Neighborhood or district
    /// </summary>
    public string? Neighborhood { get; set; }

    /// <summary>
    /// County name
    /// </summary>
    public string? County { get; set; }
}

/// <summary>
/// Request to geocode a boat listing
/// </summary>
public class GeocodeBoatRequest
{
    /// <summary>
    /// Boat listing ID to geocode
    /// </summary>
    public int BoatListingId { get; set; }

    /// <summary>
    /// Force re-geocoding even if coordinates already exist
    /// </summary>
    public bool ForceRefresh { get; set; } = false;
}

/// <summary>
/// Status of geocoding operations
/// </summary>
public class GeocodingStatusDto
{
    /// <summary>
    /// Number of boats waiting to be geocoded
    /// </summary>
    public int PendingCount { get; set; }

    /// <summary>
    /// Number of boats successfully geocoded
    /// </summary>
    public int GeocodedCount { get; set; }

    /// <summary>
    /// Number of boats that failed geocoding
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    /// Total boats with location text but no coordinates
    /// </summary>
    public int MissingCoordinatesCount { get; set; }

    /// <summary>
    /// Last time geocoding job ran
    /// </summary>
    public DateTime? LastRunTime { get; set; }

    /// <summary>
    /// Next scheduled run time
    /// </summary>
    public DateTime? NextRunTime { get; set; }

    /// <summary>
    /// Whether geocoding is currently running
    /// </summary>
    public bool IsRunning { get; set; }
}
