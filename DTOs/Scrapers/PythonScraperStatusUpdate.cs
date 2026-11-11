using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for Python scraper status update callbacks
/// Must match the payload structure sent from Python aspnet_client.py
/// </summary>
public class PythonScraperStatusUpdate
{
    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "RunId must be greater than 0")]
    public int RunId { get; set; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "ScraperConfigurationId must be greater than 0")]
    public int ScraperConfigurationId { get; set; }

    public string? SessionId { get; set; }

    [Required]
    [StringLength(50, MinimumLength = 1, ErrorMessage = "Status must be between 1 and 50 characters")]
    public string Status { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }
    public string? StackTrace { get; set; }
    public Dictionary<string, object>? Details { get; set; }
    public CrawlResultDto? Results { get; set; }
}