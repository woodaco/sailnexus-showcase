namespace SailNexus.Services.Boats.ContentStorage;

/// <summary>
/// Three-tier remote image downloader for the content-addressable image
/// store. Lifted from the old <c>IContentAddressableImageStorage</c>
/// god-interface as part of the T-0688 image-trio split.
///
/// Tiers (best to worst): direct HTTP → FlareSolverr proxy →
/// Python scraper service. Successfully downloaded bytes are immediately
/// persisted via the writer (deduplication preserved).
/// </summary>
public interface IContentAddressableImageDownloader
{
    /// <summary>Download + store, no listing-page context (uses CDN-derived Referer only).</summary>
    Task<ImageStorageResult> DownloadAndStoreAsync(string imageUrl);

    /// <summary>
    /// Download + store with optional listing page URL context for better
    /// cookie/session resolution when solving CDN challenges via
    /// FlareSolverr.
    /// </summary>
    Task<ImageStorageResult> DownloadAndStoreAsync(string imageUrl, string? listingPageUrl);
}
