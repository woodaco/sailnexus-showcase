namespace SailNexus.Services.DataQuality;
public interface IDeduplicationService
{
    string NormalizeSource(string source);

    /// <summary>
    /// Normalize URL for consistent comparison.
    /// - Removes tracking params (utm_*, fbclid, gclid, msclkid, ref, source, medium, campaign)
    /// - Lowercases scheme and host
    /// - Sorts query parameters
    /// - Removes fragments
    /// </summary>
    /// <param name="url">The URL to normalize</param>
    /// <returns>Normalized URL</returns>
    string NormalizeUrl(string url);

    string? NormalizeHIN(string? hin);

    /// <summary>
    /// Extract listing ID from URL using common patterns.
    /// Supports patterns like /boat/123, /listing/456, /789
    /// </summary>
    /// <param name="url">The URL to extract ID from</param>
    /// <returns>Extracted ID or null if not found</returns>
    string? ExtractListingIdFromUrl(string url);

    decimal CalculateSimilarityScore(
        string? hin1, string? hin2,
        string? title1, string? title2,
        decimal? price1, decimal? price2,
        int? year1, int? year2,
        string? make1, string? make2,
        string? model1, string? model2,
        decimal? length1, decimal? length2);
}
