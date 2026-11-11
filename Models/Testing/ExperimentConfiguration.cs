using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Testing;

/// <summary>
/// Represents an A/B testing experiment configuration.
/// Experiments can test different recommendation strategies, UI layouts,
/// or algorithm parameters to measure their impact on user engagement.
/// </summary>
public class ExperimentConfiguration
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Unique identifier for this experiment (e.g., "recommendation-strategy-v2")
    /// </summary>
    [MaxLength(100)]
    public string ExperimentId { get; set; } = "";

    [MaxLength(200)]
    public string ExperimentName { get; set; } = "";

    /// <summary>
    /// Description of what this experiment tests
    /// </summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// Primary metric to measure (e.g., click_rate, conversion_rate, engagement_score)
    /// </summary>
    [MaxLength(50)]
    public string TargetMetric { get; set; } = "click_rate";

    /// <summary>
    /// Percentage of users to include in this experiment (0.0 to 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal TrafficAllocation { get; set; } = 1.0m;

    /// <summary>
    /// Minimum sample size required before drawing conclusions
    /// </summary>
    public int MinSampleSize { get; set; } = 100;

    /// <summary>
    /// Current status of the experiment
    /// </summary>
    public ExperimentStatus Status { get; set; } = ExperimentStatus.Draft;

    /// <summary>
    /// When this experiment was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this experiment started running
    /// </summary>
    public DateTime? StartDate { get; set; }

    /// <summary>
    /// When this experiment ended
    /// </summary>
    public DateTime? EndDate { get; set; }

    /// <summary>
    /// Creator of this experiment
    /// </summary>
    [MaxLength(100)]
    public string? CreatedBy { get; set; }

    /// <summary>
    /// Variants (treatment groups) for this experiment
    /// </summary>
    public virtual ICollection<ExperimentVariant> Variants { get; set; } = new List<ExperimentVariant>();

    /// <summary>
    /// User assignments for this experiment
    /// </summary>
    public virtual ICollection<ExperimentAssignment> Assignments { get; set; } = new List<ExperimentAssignment>();
}

/// <summary>
/// Status of an A/B testing experiment
/// </summary>
public enum ExperimentStatus
{
    Draft = 0,
    Running = 1,
    Paused = 2,
    Completed = 3,
    Cancelled = 4
}
