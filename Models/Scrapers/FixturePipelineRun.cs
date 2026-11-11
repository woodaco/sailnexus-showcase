using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Persists fixture pipeline run state to the database for audit trail and visibility.
/// Synced from the Python service via callback on every state change.
/// </summary>
public class FixturePipelineRun
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Python-side run identifier for correlation
    /// </summary>
    [MaxLength(100)]
    public string? PythonRunId { get; set; }

    /// <summary>
    /// Current status: idle, capturing, extracting, completed, error, cancelled
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Status { get; set; } = "idle";

    public DateTime StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public int FixturesCaptured { get; set; }

    public int ListingsExtracted { get; set; }

    public int ModelsExtracted { get; set; }

    [MaxLength(500)]
    public string? CurrentFixture { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ErrorMessage { get; set; }

    public int? DurationMs { get; set; }

    /// <summary>
    /// How this run was triggered: manual, scheduled, api
    /// </summary>
    [MaxLength(50)]
    public string? TriggeredBy { get; set; }

    /// <summary>
    /// Additional metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RunMetadataJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
