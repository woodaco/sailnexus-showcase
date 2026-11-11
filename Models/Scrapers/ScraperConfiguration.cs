using SailNexus.DTOs.Scrapers;
using SailNexus.Models.LlmTemplates;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Optimized scraper configuration for Crawl4AI integration
/// </summary>
public class ScraperConfiguration
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = "";

    [Required]
    [MaxLength(200)]
    public string TargetUrl { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public string? ScheduleCron { get; set; }

    public int IntervalMinutes { get; set; } = 60;

    /// <summary>
    /// Number of items to process per batch (for performance tuning)
    /// </summary>
    public int BatchSize { get; set; } = 10;

    /// <summary>
    /// Delay between page requests in milliseconds (for rate limiting)
    /// </summary>
    public int PageDelay { get; set; } = 1000;

    /// <summary>
    /// Request timeout in seconds
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    public DateTime? LastRun { get; set; }

    public DateTime? NextRun { get; set; }

    public ScraperStatus Status { get; set; } = ScraperStatus.Idle;

    public string? LastError { get; set; }

    public int SuccessfulRuns { get; set; } = 0;

    public int FailedRuns { get; set; } = 0;

    public int TotalItemsScraped { get; set; } = 0;

    // Strongly-typed Crawl4AI configuration
    public virtual BrowserConfig? BrowserConfig { get; set; }
    public virtual CrawlerRunConfig? Config { get; set; }
    public virtual DiscoveryConfig? DiscoveryConfig { get; set; }
    public virtual DomainConfig? DomainConfig { get; set; }
    public virtual ExtractionConfig? ExtractionConfig { get; set; }

    /// <summary>
    /// Enable intelligent scraping that can detect and process both boat models and listings
    /// The scraper will use AI to determine what type of data it found and process accordingly
    /// </summary>
    public bool IntelligentScrapingEnabled { get; set; } = true;

    /// <summary>
    /// Primary data type this scraper targets: "boat_models", "boat_listings", "intelligent_dual"
    /// </summary>
    [MaxLength(50)]
    public string DataType { get; set; } = "intelligent_dual";

    /// <summary>
    /// Whether to automatically create boat models when processing listings that reference unknown boats
    /// </summary>
    public bool AutoCreateBoatModels { get; set; } = true;

    public int? ScraperTemplateId { get; set; }
    public virtual ScraperTemplate? ScraperTemplate { get; set; }

    public string? TimeZone { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string CreatedBy { get; set; } = "";

    public string? UpdatedBy { get; set; }

    public int? LlmGeneratedTemplateId { get; set; }
    public virtual LlmGeneratedTemplate? LlmGeneratedTemplate { get; set; }

    // Boat specifications scraping support
    public bool BoatSpecsEnabled { get; set; } = false;

    [MaxLength(2000)]
    public string? SpecsTargetSites { get; set; }

    /// <summary>
    /// Strongly-typed boat specification schema
    /// </summary>
    public virtual BoatListingSchema? BoatSpecsSchema { get; set; }

    [MaxLength(100)]
    public string? BoatSpecsDataType { get; set; }

    // ========== Auto-Approve Configuration ==========

    /// <summary>
    /// Whether auto-approval is enabled for this scraper source
    /// </summary>
    public bool AutoApproveEnabled { get; set; } = false;

    /// <summary>
    /// Minimum quality score required for auto-approval (0.0-1.0)
    /// </summary>
    public double AutoApproveMinQuality { get; set; } = 0.9;

    /// <summary>
    /// Minimum extraction confidence required for auto-approval (0.0-1.0)
    /// </summary>
    public double AutoApproveMinConfidence { get; set; } = 0.85;

    /// <summary>
    /// If true, all extractions require human review regardless of quality
    /// </summary>
    public bool RequireHumanReviewAlways { get; set; } = true;

    // ========== Adaptive Learning Configuration ==========

    /// <summary>
    /// JSON containing learned extraction rules from feedback processing
    /// Format: { avoidSelectors: [...], validationRules: [...], parsingRules: [...], fallbackRules: [...] }
    /// </summary>
    public string? LearnedRulesJson { get; set; }

    /// <summary>
    /// When learned rules were last applied to this configuration
    /// </summary>
    public DateTime? LearnedRulesAppliedAt { get; set; }

    /// <summary>
    /// Number of extraction feedbacks that have contributed to learning for this scraper
    /// </summary>
    public int FeedbacksProcessed { get; set; }

    /// <summary>
    /// Total extraction rules generated from feedback for this scraper's domain
    /// </summary>
    public int LearnedRulesCount { get; set; }

    // Navigation properties
    public ICollection<ScraperRun> ScraperRuns { get; set; } = new List<ScraperRun>();
}
