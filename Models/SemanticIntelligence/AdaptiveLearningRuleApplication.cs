using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// One row per invocation of an <see cref="AdaptiveLearningRule"/> during
/// extraction. Replaces the previous "ApplicationHistory" JSON blob with
/// real columns so the optimizer can aggregate, time-bucket, and drill in.
/// </summary>
public class AdaptiveLearningRuleApplication
{
    [Key]
    public long Id { get; set; }

    public int RuleId { get; set; }
    [ForeignKey(nameof(RuleId))]
    public virtual AdaptiveLearningRule? Rule { get; set; }

    /// <summary>
    /// Scraper run this application happened during. Set whenever the
    /// rule fires inside the normal extraction pipeline; nullable for
    /// manual replays or backfills.
    /// </summary>
    public int? ScraperRunId { get; set; }
    [ForeignKey(nameof(ScraperRunId))]
    public virtual ScraperRun? ScraperRun { get; set; }

    /// <summary>
    /// Boat listing the extraction targeted. Nullable when the rule fires
    /// before any listing row is created (e.g. discovery-stage rules) or
    /// when the listing was later soft-deleted.
    /// </summary>
    public int? BoatListingId { get; set; }
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    public AdaptiveLearningRuleOutcome Outcome { get; set; }

    [MaxLength(100)]
    public string? ExtractedFieldName { get; set; }

    [MaxLength(255)]
    public string? Domain { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? BeforeValue { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? AfterValue { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ContextJson { get; set; }

    public long DurationMs { get; set; }

    [MaxLength(500)]
    public string? FailureReason { get; set; }
}

public enum AdaptiveLearningRuleOutcome
{
    Succeeded = 0,
    Failed = 1,
    Skipped = 2,
}
