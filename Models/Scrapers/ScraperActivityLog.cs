using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Detailed activity log for scraper runs, providing full visibility into
/// each phase, action, and metric during scraping operations.
/// </summary>
public class ScraperActivityLog
{
    public int Id { get; set; }

    // Foreign keys
    public int ScraperRunId { get; set; }
    public ScraperRun ScraperRun { get; set; } = null!;

    public int ScraperConfigurationId { get; set; }
    public ScraperConfiguration ScraperConfiguration { get; set; } = null!;

    // Timestamp
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Phase information - ELIMINATES "unknown" status
    [MaxLength(50)]
    public string Phase { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? SubPhase { get; set; }

    [MaxLength(100)]
    public string? PhaseDisplayName { get; set; }

    [MaxLength(100)]
    public string? SubPhaseDisplayName { get; set; }

    // Progress metrics
    public int ProgressPercentage { get; set; }
    public int PhaseProgress { get; set; }

    // Item counts
    public int ItemsFound { get; set; }
    public int ItemsProcessed { get; set; }
    public int ItemsSuccessful { get; set; }
    public int ItemsFailed { get; set; }

    // Current activity
    [MaxLength(2000)]
    public string? CurrentUrl { get; set; }

    [MaxLength(500)]
    public string? CurrentAction { get; set; }

    [MaxLength(500)]
    public string? CurrentElement { get; set; }

    // Timing (in milliseconds)
    public long PhaseElapsedMs { get; set; }
    public long? EstimatedRemainingMs { get; set; }
    public long TotalElapsedMs { get; set; }

    // Quality metrics
    [Column(TypeName = "decimal(5,4)")]
    public decimal AverageQualityScore { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal ExtractionConfidence { get; set; }

    // Resource usage
    public int PagesLoaded { get; set; }
    public long BytesDownloaded { get; set; }
    public int RequestsMade { get; set; }
    public int ErrorsEncountered { get; set; }

    // JSON blobs for complex nested data
    [Column(TypeName = "nvarchar(max)")]
    public string? BrowserStateJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? DiscoveryStatsJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ExtraDataJson { get; set; }
}
