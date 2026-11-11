using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Models.Extractions;

namespace SailNexus.Models.ModelLab;

/// <summary>
/// One invocation of the Model Comparison Lab — a single captured DOM
/// replayed against N LLM models for side-by-side evaluation. The
/// results of each individual model run live in
/// <see cref="ModelComparisonResult"/> children.
/// </summary>
public class ModelComparisonRun
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// UUID supplied by the frontend that started the run. Used to
    /// correlate the Python subprocess output + callback report with
    /// the database row that launched it.
    /// </summary>
    [Required]
    [MaxLength(36)]
    public string RunGuid { get; set; } = default!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }

    /// <summary>"capture" or "fixture".</summary>
    [Required]
    [MaxLength(20)]
    public string SourceType { get; set; } = default!;

    /// <summary>FK to <see cref="DomReplayCapture"/> when SourceType=capture.</summary>
    public int? DomReplayCaptureId { get; set; }

    /// <summary>"site/name" when SourceType=fixture.</summary>
    [MaxLength(200)]
    public string? FixtureKey { get; set; }

    /// <summary>
    /// ExtractionTemplate key (e.g., "boat_listing", "sailboat_specs").
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string TemplateKey { get; set; } = "boat_listing";

    /// <summary>
    /// SHA-256 of the HTML content at run time. Lets us detect when
    /// a re-opened run's source has drifted (capture was re-scraped or
    /// fixture was regenerated).
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string SourceHash { get; set; } = default!;

    [MaxLength(1000)]
    public string? SourceUrl { get; set; }

    /// <summary>
    /// Ground-truth JSON snapshot (flat key→value dict). Optional —
    /// runs without ground truth still produce completeness scores.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? GroundTruthJson { get; set; }

    /// <summary>Lifecycle status. Stored as int; see <see cref="ModelComparisonRunStatus"/>.</summary>
    public ModelComparisonRunStatus Status { get; set; } = ModelComparisonRunStatus.Running;

    public int? DurationMs { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Machine-readable warnings from the run (e.g., server collision
    /// notes). JSON array of strings.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? WarningsJson { get; set; }

    /// <summary>Per-metric winner model IDs — JSON dict.</summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? WinnersJson { get; set; }

    /// <summary>Optional batch grouping for N-fixture × N-model matrix runs.</summary>
    public int? BatchId { get; set; }

    // ── Navigation ──

    [ForeignKey(nameof(DomReplayCaptureId))]
    public virtual DomReplayCapture? DomReplayCapture { get; set; }

    public virtual ICollection<ModelComparisonResult> Results { get; set; }
        = new List<ModelComparisonResult>();
}
