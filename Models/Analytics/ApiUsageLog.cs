using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Analytics;

/// <summary>
/// Tracks API usage for subscription quota management
/// </summary>
public class ApiUsageLog
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// User ID who made the API call
    /// </summary>
    [Required]
    [MaxLength(450)]
    public required string UserId { get; set; }

    /// <summary>
    /// API endpoint that was called
    /// </summary>
    [Required]
    [MaxLength(500)]
    public required string Endpoint { get; set; }

    /// <summary>
    /// When the API call was made
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// HTTP method used (GET, POST, etc.)
    /// </summary>
    [MaxLength(10)]
    public string RequestMethod { get; set; } = "GET";

    /// <summary>
    /// HTTP response status code
    /// </summary>
    public int ResponseStatusCode { get; set; }

    public long ResponseTimeMs { get; set; }

    public long? RequestSizeBytes { get; set; }

    public long? ResponseSizeBytes { get; set; }

    [MaxLength(45)]
    public string? ClientIpAddress { get; set; }

    /// <summary>
    /// User agent string
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }
}
