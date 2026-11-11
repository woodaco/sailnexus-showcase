using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Testing;

/// <summary>
/// Represents a variant (treatment group) within an A/B testing experiment.
/// Each variant can have different configuration parameters for the system being tested.
/// </summary>
public class ExperimentVariant
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the parent experiment
    /// </summary>
    public int ExperimentConfigurationId { get; set; }
    [ForeignKey(nameof(ExperimentConfigurationId))]
    public virtual ExperimentConfiguration? Experiment { get; set; }

    /// <summary>
    /// Unique identifier for this variant within the experiment (e.g., "control", "treatment_a")
    /// </summary>
    [MaxLength(50)]
    public string VariantId { get; set; } = "";

    [MaxLength(100)]
    public string VariantName { get; set; } = "";

    /// <summary>
    /// Traffic weight for this variant (relative to other variants in same experiment)
    /// Normalized so all variants sum to 1.0
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal TrafficWeight { get; set; } = 0.5m;

    /// <summary>
    /// Whether this is the control (baseline) variant
    /// </summary>
    public bool IsControl { get; set; } = false;

    /// <summary>
    /// JSON configuration for this variant's strategy/behavior
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? StrategyConfiguration { get; set; }

    /// <summary>
    /// Description of what makes this variant different
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Aggregated metrics for this variant
    /// </summary>
    public int TotalAssignments { get; set; } = 0;
    public int TotalConversions { get; set; } = 0;

    [Column(TypeName = "decimal(10,4)")]
    public decimal? ConversionRate { get; set; }

    [Column(TypeName = "decimal(10,4)")]
    public decimal? AverageMetricValue { get; set; }

    /// <summary>
    /// When this variant was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Results recorded for this variant
    /// </summary>
    public virtual ICollection<ExperimentResult> Results { get; set; } = new List<ExperimentResult>();
}
