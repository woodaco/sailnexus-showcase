namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for Python scraper listings update callbacks
/// </summary>
public class PythonScraperListingsUpdate
{
    public int RunId { get; set; }
    public List<ExtractedListingDto> Listings { get; set; } = new();
}