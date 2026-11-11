namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request to bulk scrape boat specifications for multiple boats
/// </summary>
public class BulkBoatSpecsScrapingRequest
{
    /// <summary>
    /// List of boat IDs to scrape specifications for
    /// </summary>
    public List<int> BoatIds { get; set; } = new();

    /// <summary>
    /// Whether to use intelligent discovery to find additional sources
    /// </summary>
    public bool UseIntelligentDiscovery { get; set; } = true;

    /// <summary>
    /// Maximum number of boats to process (safety limit)
    /// </summary>
    public int MaxBoats { get; set; } = 50;

    /// <summary>
    /// Priority of the scraping jobs (1-5, where 5 is highest)
    /// </summary>
    public int Priority { get; set; } = 3;

    /// <summary>
    /// Whether to overwrite existing data if found
    /// </summary>
    public bool OverwriteExisting { get; set; } = false;

    /// <summary>
    /// Maximum time to spend on each boat (in minutes)
    /// </summary>
    public int MaxTimeoutMinutesPerBoat { get; set; } = 5;

    /// <summary>
    /// Maximum concurrent scraping operations
    /// </summary>
    public int MaxConcurrency { get; set; } = 3;
}