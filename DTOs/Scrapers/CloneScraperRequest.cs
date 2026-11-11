namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request DTO for cloning a scraper configuration.
/// </summary>
public class CloneScraperRequest
{
    /// <summary>
    /// Optional custom name for the cloned scraper.
    /// If not provided, defaults to "Copy of [Original Name]".
    /// </summary>
    public string? NewName { get; set; }
}
