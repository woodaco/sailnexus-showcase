using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Processes scraper output and extracts structured listing information.
/// Pure — no repositories, no DbContext, no external services. All data is
/// passed in as parameters and returned as results.
/// </summary>
public interface IScraperDataEngine
{
    ScraperDataExtractionResult ExtractListingsFromCrawlResult(CrawlResultDto crawlResult);

    /// <summary>Handles JSON arrays, JSON objects, and text with embedded JSON.</summary>
    List<ExtractedListingData> ExtractListingsFromRawLlmOutput(string rawOutput);

    ExtractedListingData? ParseExtractedContent(Dictionary<string, object> extractedContent);

    /// <summary>
    /// Converts extracted listing data to a <see cref="BoatListing"/> entity.
    /// BoatId is intentionally not set — that requires a DB lookup which
    /// happens in the manager layer.
    /// </summary>
    BoatListing ConvertToBoatListing(
        ExtractedListingData data,
        string sourceUrl,
        CrawlMediaCollection? mediaData = null,
        CrawlLinksCollection? linksData = null);

    /// <returns>Validated and cleaned data, or null if invalid.</returns>
    ExtractedListingData? ValidateAndCleanListingData(ExtractedListingData data);

    BoatMatchingInput BuildMatchingInputFromListing(BoatListing listing);

    /// <summary>Modifies <paramref name="existing"/> in-place with fields from <paramref name="updated"/>.</summary>
    void UpdateExistingListing(BoatListing existing, BoatListing updated);

    /// <returns>Quality score from 0.0 (poor) to 1.0 (excellent) based on field completeness.</returns>
    double CalculateExtractionQuality(ExtractedListingData data);

    /// <returns>"EXCELLENT", "GOOD", "ACCEPTABLE", or "POOR".</returns>
    string GetQualityLevel(double qualityScore);

    List<ExtractedListingData> DeduplicateListingsByUrl(
        List<ExtractedListingData> listings,
        string sourceUrl);

    /// <summary>
    /// Normalizes a listing URL for stable duplicate detection: lowercases
    /// scheme/host, removes fragments, strips common tracking params
    /// (utm_*, fbclid, gclid, etc.), sorts query parameters, trims trailing slash.
    /// </summary>
    string NormalizeListingUrl(string? url);

    /// <summary>Maps known domains to display names (e.g., "www.yachtworld.com" → "YachtWorld").</summary>
    string GetSourceNameFromUrl(string? url);

    bool IsValidImageUrl(string? url);
}

public class ScraperDataExtractionResult
{
    public bool Success { get; set; }
    public List<ExtractedListingData> ListingsData { get; set; } = new();
    public CrawlMediaCollection? MediaData { get; set; }
    public CrawlLinksCollection? LinksData { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string? RawDataSample { get; set; }
}

public class ScraperDataProcessingResult
{
    public bool Success { get; set; }
    public int ProcessedCount { get; set; }
    public int NewListings { get; set; }
    public int UpdatedListings { get; set; }
    public int PendingReviews { get; set; }
    public int ErroredListings { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public TimeSpan ProcessingTime { get; set; }
    public string? RawDataSample { get; set; }
}

public class ListingProcessingStats
{
    public int TotalProcessed { get; set; }
    public int NewListings { get; set; }
    public int UpdatedListings { get; set; }
    public int PendingReviews { get; set; }
    public int Errors { get; set; }
    public List<string> ErrorMessages { get; set; } = new();
    public TimeSpan ProcessingDuration { get; set; }
}

