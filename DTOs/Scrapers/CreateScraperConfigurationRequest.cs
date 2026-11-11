namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request model for creating a new scraper configuration
/// </summary>
public class CreateScraperConfigurationRequest
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string TargetUrl { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string? ScheduleCron { get; set; }
    public int IntervalMinutes { get; set; } = 60;
    public string? ConfigurationJson { get; set; }
}