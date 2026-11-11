using SailNexus.Models.Extractions;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Captures a complete extraction pipeline run for debugging and replay testing.
/// Records every stage of extraction from URL input to final output.
/// </summary>
public class ExtractionPipelineCapture
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The scraper run this capture belongs to (null for fixture/seed extractions)
    /// </summary>
    public int? ScraperRunId { get; set; }

    /// <summary>
    /// The scraper configuration used (null for fixture/seed extractions)
    /// </summary>
    public int? ScraperConfigurationId { get; set; }

    /// <summary>
    /// When this capture was recorded
    /// </summary>
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The URL that was scraped
    /// </summary>
    [Required]
    [MaxLength(2048)]
    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>
    /// Domain extracted from URL for filtering
    /// </summary>
    [MaxLength(255)]
    public string Domain { get; set; } = string.Empty;

    // ========== Overall Status ==========

    /// <summary>
    /// Whether the extraction succeeded overall
    /// </summary>
    public bool ExtractionSuccess { get; set; }

    /// <summary>
    /// The final stage reached (completed or failed at)
    /// </summary>
    [MaxLength(100)]
    public string FinalStage { get; set; } = string.Empty;

    /// <summary>
    /// Total time for the entire pipeline
    /// </summary>
    public double TotalDurationMs { get; set; }

    /// <summary>
    /// Overall error message if failed
    /// </summary>
    public string? OverallError { get; set; }

    // ========== Quality Metrics ==========

    /// <summary>
    /// Quality score (0.0-1.0)
    /// </summary>
    public double QualityScore { get; set; }

    /// <summary>
    /// Quality level: EXCELLENT, GOOD, ACCEPTABLE, POOR, FAILED
    /// </summary>
    [MaxLength(20)]
    public string QualityLevel { get; set; } = "UNKNOWN";

    // ========== Extracted Data ==========

    /// <summary>
    /// Final extracted data as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedDataJson { get; set; }

    // ========== Replay Tracking ==========

    /// <summary>
    /// When this capture was last replayed
    /// </summary>
    public DateTime? LastReplayedAt { get; set; }

    /// <summary>
    /// Result of last replay as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ReplayResultJson { get; set; }

    /// <summary>
    /// Did the replay parse better than original?
    /// </summary>
    public bool? ReplayImproved { get; set; }

    /// <summary>
    /// Did the replay parse worse than original?
    /// </summary>
    public bool? ReplayRegressed { get; set; }

    // ========== Review Status ==========

    /// <summary>
    /// Whether this capture has visual DOM data for replay
    /// </summary>
    public bool HasVisualCapture { get; set; }

    /// <summary>
    /// Current review status if in moderation queue
    /// </summary>
    [MaxLength(50)]
    public string? ReviewStatus { get; set; }

    // ========== Frontier Metadata ==========
    // Threaded from the FrontierEntry at pop time so the fixture pipeline
    // and the moderator review UI can see WHY this URL was chosen.

    /// <summary>
    /// The best-available frontier score at the moment this URL was popped
    /// from the priority queue. Range 0.0–1.0. Null on captures that
    /// predate the frontier rewrite or come from non-frontier paths
    /// (fixture re-extractions, manual single-URL scrapes).
    /// </summary>
    public double? FrontierScore { get; set; }

    /// <summary>
    /// The URL category assigned by the scorer: detail, listing, pagination,
    /// navigation, excluded, or unknown. Matches
    /// <see cref="Constants.UrlClassificationDefaults.Category"/>.
    /// </summary>
    [MaxLength(32)]
    public string? FrontierCategory { get; set; }

    /// <summary>
    /// Which scoring tier decided: pattern_cache, keyword, llm, or exclusion.
    /// Tells the moderator whether the LLM was involved or the pattern cache
    /// short-circuited.
    /// </summary>
    [MaxLength(32)]
    public string? FrontierScoreTier { get; set; }

    /// <summary>
    /// The SHA256 template hash from the URL normalizer. Links this capture
    /// back to the <see cref="SemanticIntelligence.UrlClassificationPattern"/>
    /// row so fixture promotion can trace the URL template's learning state.
    /// </summary>
    [MaxLength(64)]
    public string? FrontierTemplateHash { get; set; }

    // ========== Learning Rules ==========

    /// <summary>
    /// JSON array of applied learning rule information.
    /// Contains rule IDs, names, types, and impact metrics.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? AppliedLearningRulesJson { get; set; }

    /// <summary>
    /// Count of learning rules that were applied during extraction
    /// </summary>
    public int AppliedLearningRulesCount { get; set; }

    // ========== Navigation ==========

    /// <summary>
    /// All pipeline steps for this capture
    /// </summary>
    public virtual ICollection<ExtractionPipelineStep> Steps { get; set; } = new List<ExtractionPipelineStep>();

    /// <summary>
    /// Navigation to scraper run
    /// </summary>
    [ForeignKey(nameof(ScraperRunId))]
    public virtual ScraperRun? ScraperRun { get; set; }

    /// <summary>
    /// Navigation to scraper configuration
    /// </summary>
    [ForeignKey(nameof(ScraperConfigurationId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>
    /// DOM replay capture for visual debugging
    /// </summary>
    public virtual DomReplayCapture? DomReplayCapture { get; set; }

    /// <summary>
    /// Extraction review for moderation
    /// </summary>
    public virtual ExtractionReview? ExtractionReview { get; set; }
}
