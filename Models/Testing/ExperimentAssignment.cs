using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Testing;

/// <summary>
/// Tracks which users are assigned to which experiment variants.
/// Ensures consistent experience for each user throughout the experiment.
/// </summary>
public class ExperimentAssignment
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the experiment
    /// </summary>
    public int ExperimentConfigurationId { get; set; }
    [ForeignKey(nameof(ExperimentConfigurationId))]
    public virtual ExperimentConfiguration? Experiment { get; set; }

    /// <summary>
    /// Reference to the assigned variant
    /// </summary>
    public int ExperimentVariantId { get; set; }
    [ForeignKey(nameof(ExperimentVariantId))]
    public virtual ExperimentVariant? Variant { get; set; }

    /// <summary>
    /// User who was assigned to this variant
    /// </summary>
    public int UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    /// <summary>
    /// When this assignment was made
    /// </summary>
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Hash used for deterministic assignment (based on user ID + experiment ID)
    /// </summary>
    [MaxLength(64)]
    public string? AssignmentHash { get; set; }

    /// <summary>
    /// Whether this assignment is still active
    /// </summary>
    public bool IsActive { get; set; } = true;
}
