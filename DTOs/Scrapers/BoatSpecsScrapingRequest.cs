namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request to scrape boat specifications from external sources
/// </summary>
public class BoatSpecsScrapingRequest
{
    /// <summary>
    /// Specific URLs to scrape from (optional)
    /// </summary>
    public List<string>? TargetUrls { get; set; }

    /// <summary>
    /// Whether to use intelligent discovery to find additional sources
    /// </summary>
    public bool UseIntelligentDiscovery { get; set; } = true;

    /// <summary>
    /// Additional search terms to help with discovery
    /// </summary>
    public List<string>? AdditionalSearchTerms { get; set; }

    /// <summary>
    /// Priority of the scraping job (1-5, where 5 is highest)
    /// </summary>
    public int Priority { get; set; } = 3;

    /// <summary>
    /// Whether to overwrite existing data if found
    /// </summary>
    public bool OverwriteExisting { get; set; } = false;

    /// <summary>
    /// Maximum time to spend on scraping (in minutes)
    /// </summary>
    public int MaxTimeoutMinutes { get; set; } = 10;
}