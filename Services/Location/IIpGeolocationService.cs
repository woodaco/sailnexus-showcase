namespace SailNexus.Services.Location;

/// <summary>
/// Service for geolocating IP addresses to physical locations.
/// Used for security monitoring and anomaly detection.
/// </summary>
public interface IIpGeolocationService
{
    Task<IpGeolocationResult?> GetLocationAsync(string ipAddress, CancellationToken cancellationToken = default);

    Task<Dictionary<string, IpGeolocationResult?>> GetLocationsAsync(
        IEnumerable<string> ipAddresses,
        CancellationToken cancellationToken = default);

    Task<bool> IsVpnOrProxyAsync(string ipAddress, CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of an IP geolocation lookup.
/// </summary>
public class IpGeolocationResult
{
    /// <summary>
    /// The IP address that was looked up
    /// </summary>
    public string IpAddress { get; set; } = string.Empty;

    /// <summary>
    /// Latitude coordinate
    /// </summary>
    public double Latitude { get; set; }

    /// <summary>
    /// Longitude coordinate
    /// </summary>
    public double Longitude { get; set; }

    /// <summary>
    /// City name
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// Region/State name
    /// </summary>
    public string? Region { get; set; }

    /// <summary>
    /// Region/State code (e.g., "CA" for California)
    /// </summary>
    public string? RegionCode { get; set; }

    /// <summary>
    /// Country name
    /// </summary>
    public string? Country { get; set; }

    /// <summary>
    /// Two-letter country code (ISO 3166-1 alpha-2)
    /// </summary>
    public string? CountryCode { get; set; }

    /// <summary>
    /// Postal/ZIP code
    /// </summary>
    public string? PostalCode { get; set; }

    /// <summary>
    /// Timezone identifier (e.g., "America/Los_Angeles")
    /// </summary>
    public string? Timezone { get; set; }

    /// <summary>
    /// Internet Service Provider name
    /// </summary>
    public string? Isp { get; set; }

    /// <summary>
    /// Organization name (if available)
    /// </summary>
    public string? Organization { get; set; }

    /// <summary>
    /// Autonomous System number
    /// </summary>
    public string? Asn { get; set; }

    /// <summary>
    /// Whether the IP is from a known hosting/datacenter
    /// </summary>
    public bool IsHosting { get; set; }

    /// <summary>
    /// Whether the IP is from a known proxy service
    /// </summary>
    public bool IsProxy { get; set; }

    /// <summary>
    /// Whether the IP is from a mobile network
    /// </summary>
    public bool IsMobile { get; set; }

    /// <summary>
    /// Timestamp when this result was retrieved
    /// </summary>
    public DateTime RetrievedAt { get; set; } = DateTime.UtcNow;
    public string GetFormattedLocation()
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(City)) parts.Add(City);
        if (!string.IsNullOrEmpty(RegionCode)) parts.Add(RegionCode);
        else if (!string.IsNullOrEmpty(Region)) parts.Add(Region);
        if (!string.IsNullOrEmpty(CountryCode)) parts.Add(CountryCode);
        else if (!string.IsNullOrEmpty(Country)) parts.Add(Country);

        return parts.Count > 0 ? string.Join(", ", parts) : "Unknown";
    }
}
