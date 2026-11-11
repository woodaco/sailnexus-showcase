using System.ComponentModel.DataAnnotations.Schema;
namespace SailNexus.Models.Scrapers;

/// <summary>
/// Optimized scraper run record for Crawl4AI integration
/// </summary>
public class ScraperRun
{
    public int Id { get; set; }

    public int ScraperConfigurationId { get; set; }

    public ScraperConfiguration ScraperConfiguration { get; set; } = null!;

    // Time tracking
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public DateTime? LastHeartbeat { get; set; }

    /// <summary>
    /// Duration of the run. Returns null if EndTime is not set.
    /// Returns TimeSpan.Zero if EndTime is before StartTime (invalid data).
    /// </summary>
    public TimeSpan? Duration
    {
        get
        {
            if (!EndTime.HasValue) return null;

            var duration = EndTime.Value - StartTime;
            // Guard against negative durations from corrupted timing data
            return duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        }
    }

    // Status
    public ScraperRunStatus Status { get; set; } = ScraperRunStatus.Running;
    [NotMapped]
    public string StatusString => Status.ToString();

    // Core metrics
    public int ItemsFound { get; set; } = 0;
    public int ItemsProcessed { get; set; } = 0;
    public int ItemsAdded { get; set; } = 0;
    public int ItemsUpdated { get; set; } = 0;
    public int ItemsSkipped { get; set; } = 0;
    public int ItemsErrored { get; set; } = 0;

    // Error handling
    public string? ErrorMessage { get; set; }
    public string? StackTrace { get; set; }
    public List<string> Errors { get; set; } = new List<string>();

    // Performance metrics
    public int HttpRequests { get; set; } = 0;
    public int HttpErrors { get; set; } = 0;
    public long BytesDownloaded { get; set; } = 0;
    public double AverageResponseTime { get; set; } = 0;

    // Logging
    public string? LogOutput { get; set; }

    // Frontier metrics — populated at run completion by the Python scraper's
    // ScrapingOrchestrator via the existing report_scraping_completed callback.
    // Null on runs that predate the frontier rewrite.
    public int? FrontierUrlsScored { get; set; }
    public int? FrontierLlmCallsUsed { get; set; }
    public double? FrontierPatternCacheHitRate { get; set; }

    /// <summary>
    /// When true, this run executed the full extraction pipeline (anti-bot, extraction,
    /// normalization, validation) but skipped DB persistence. Listings are surfaced as
    /// preview DTOs only. See T-0324.
    /// </summary>
    public bool WasDryRun { get; set; } = false;
}
