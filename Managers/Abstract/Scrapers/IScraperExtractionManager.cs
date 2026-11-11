using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Extraction pipeline orchestration: process Crawl4AI result, raw LLM
/// fallback, and DOM-capture variants. Carved from the Extraction partial of
/// the pre-split PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IScraperExtractionManager
{
    /// <summary>Preferred processing path: consumes a Crawl4AI result.</summary>
    Task<ScraperDataProcessingResult> ProcessCrawlResultAsync(CrawlResultDto crawlResult, int runId, CancellationToken cancellationToken = default);

    /// <summary>Fallback processing path: parses raw LLM output when no structured Crawl4AI result is available.</summary>
    Task<ScraperDataProcessingResult> ProcessScrapedContentAsync(string rawLlmOutput, string sourceUrl, int runId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Preferred when DOM capture data is available — stores the captures
    /// alongside each listing for visual replay in the moderation UI.
    /// </summary>
    Task<ScraperDataProcessingResult> ProcessListingsWithDomCaptureAsync(List<ExtractedListingDto> listingDtos, int runId, CancellationToken cancellationToken = default);
}
