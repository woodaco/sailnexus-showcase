using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Testing;

/// <summary>
/// Records individual outcome events for experiment variants.
/// Used to track conversions, clicks, and other measurable events.
/// </summary>
public class ExperimentResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the variant that produced this result
    /// </summary>
    public int ExperimentVariantId { get; set; }
    [ForeignKey(nameof(ExperimentVariantId))]
    public virtual ExperimentVariant? Variant { get; set; }

    /// <summary>
    /// Reference to the user assignment
    /// </summary>
    public int ExperimentAssignmentId { get; set; }
    [ForeignKey(nameof(ExperimentAssignmentId))]
    public virtual ExperimentAssignment? Assignment { get; set; }

    /// <summary>
    /// Type of event recorded (click, conversion, engagement, etc.)
    /// </summary>
    [MaxLength(50)]
    public string EventType { get; set; } = "";

    /// <summary>
    /// Metric value for this event (1 for binary events, numeric for continuous)
    /// </summary>
    [Column(TypeName = "decimal(10,4)")]
    public decimal MetricValue { get; set; }

    /// <summary>
    /// Additional context for this event as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? EventContext { get; set; }

    /// <summary>
    /// When this result was recorded
    /// </summary>
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Session ID for grouping related events
    /// </summary>
    [MaxLength(100)]
    public string? SessionId { get; set; }
}
