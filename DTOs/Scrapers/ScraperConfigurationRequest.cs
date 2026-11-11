using SailNexus.Attributes;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scrapers;

public class ScraperConfigurationRequest
{
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Name must be between 3 and 100 characters")]
    [SafeContent]
    public string Name { get; set; } = "";

    [StringLength(500)]
    [SafeContent]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Target URL is required")]
    [ValidUrl]
    public string TargetUrl { get; set; } = "";


    public bool IsActive { get; set; } = true;

    [SafeContent]
    public string? ConfigurationJson { get; set; }
}