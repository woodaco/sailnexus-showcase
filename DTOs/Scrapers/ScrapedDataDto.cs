using SailNexus.DTOs.Boats;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for scraped boat data that can contain either Boat model data or BoatListing data
/// The AI scraper determines which type it found and populates accordingly
/// </summary>
public class ScrapedBoatDataDto
{
    /// <summary>
    /// Type of data found by AI: "boat_model", "boat_listing"
    /// </summary>
    public required string DataType { get; set; }

    /// <summary>
    /// AI confidence score about data type detection (0.0 to 1.0)
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Boat model data (null if this is a listing)
    /// </summary>
    public BoatDto? Boat { get; set; }

    /// <summary>
    /// Boat listing data (null if this is a boat model)
    /// </summary>
    public BoatListingDto? BoatListing { get; set; }

    /// <summary>
    /// Source and scraping metadata
    /// </summary>
    public required string SourceUrl { get; set; }
    public required string SourceName { get; set; }
    public DateTime ScrapedDate { get; set; }
    public string? RawContent { get; set; }
    public Dictionary<string, string> Metadata { get; set; } = new();
}

