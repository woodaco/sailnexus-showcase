using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

public class ScraperConfigurationValidationRequest
{

    [Required]
    public string TargetUrl { get; set; } = string.Empty;

    public string? ConfigurationJson { get; set; }

    public int MaxTestPages { get; set; } = 1;

    public int MaxTestListings { get; set; } = 5;

    public int TimeoutSeconds { get; set; } = 30;
}