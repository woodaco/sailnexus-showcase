using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Security;

/// <summary>
/// Tracks user login locations for geographical anomaly detection.
/// Used to detect impossible travel and unusual login patterns.
/// </summary>
public class LoginLocation
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// User ID (references Identity user)
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string UserId { get; set; }

    /// <summary>
    /// IP address used for login
    /// </summary>
    [Required]
    [MaxLength(45)]
    public required string IpAddress { get; set; }

    /// <summary>
    /// Latitude coordinate from IP geolocation
    /// </summary>
    [Column(TypeName = "decimal(10, 7)")]
    public decimal? Latitude { get; set; }

    /// <summary>
    /// Longitude coordinate from IP geolocation
    /// </summary>
    [Column(TypeName = "decimal(10, 7)")]
    public decimal? Longitude { get; set; }

    /// <summary>
    /// City name from geolocation
    /// </summary>
    [MaxLength(100)]
    public string? City { get; set; }

    /// <summary>
    /// Region/State name
    /// </summary>
    [MaxLength(100)]
    public string? Region { get; set; }

    /// <summary>
    /// Region/State code (e.g., "CA")
    /// </summary>
    [MaxLength(10)]
    public string? RegionCode { get; set; }

    /// <summary>
    /// Country name
    /// </summary>
    [MaxLength(100)]
    public string? Country { get; set; }

    /// <summary>
    /// Two-letter country code (ISO 3166-1 alpha-2)
    /// </summary>
    [MaxLength(2)]
    public string? CountryCode { get; set; }

    /// <summary>
    /// Timezone identifier
    /// </summary>
    [MaxLength(50)]
    public string? Timezone { get; set; }

    /// <summary>
    /// Internet Service Provider
    /// </summary>
    [MaxLength(200)]
    public string? Isp { get; set; }

    /// <summary>
    /// Whether the IP is from a known VPN/proxy
    /// </summary>
    public bool IsVpnOrProxy { get; set; }

    /// <summary>
    /// Whether the IP is from a hosting/datacenter
    /// </summary>
    public bool IsHosting { get; set; }

    /// <summary>
    /// Whether the IP is from a mobile network
    /// </summary>
    public bool IsMobile { get; set; }

    /// <summary>
    /// User agent string from the login request
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// Whether the login was successful
    /// </summary>
    public bool IsSuccessful { get; set; }

    /// <summary>
    /// Whether this login was flagged as anomalous
    /// </summary>
    public bool IsFlaggedAsAnomaly { get; set; }

    /// <summary>
    /// Anomaly score (0-100, higher = more suspicious)
    /// </summary>
    public int AnomalyScore { get; set; }

    /// <summary>
    /// Reason for anomaly flag (if any)
    /// </summary>
    [MaxLength(500)]
    public string? AnomalyReason { get; set; }

    /// <summary>
    /// Timestamp of the login attempt
    /// </summary>
    public DateTime LoginTime { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this record was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Get formatted location string
    /// </summary>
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
