namespace SailNexus.Models.Enums;

/// <summary>
/// Type of data being scraped, used for routing to the correct processor
/// </summary>
public enum ScraperDataType
{
    /// <summary>Generic web scraping data</summary>
    Generic = 0,
    /// <summary>Boat listing discovery (URL harvesting)</summary>
    BoatDiscovery = 1,
    /// <summary>Detailed boat specifications</summary>
    BoatSpecifications = 2,
    /// <summary>Full boat listing data</summary>
    BoatListing = 3
}
