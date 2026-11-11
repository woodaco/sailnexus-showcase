using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

public class UpdateScraperConfigurationRequest
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = "";

    [Required]
    [StringLength(500)]
    public string Description { get; set; } = "";

    [Required]
    [Url]
    public string TargetUrl { get; set; } = "";


    public bool IsActive { get; set; }

    public string? ScheduleCron { get; set; }

    [Range(1, 10080)] // 1 minute to 1 week
    public int IntervalMinutes { get; set; } = 60;

    public string? ConfigurationJson { get; set; }
}