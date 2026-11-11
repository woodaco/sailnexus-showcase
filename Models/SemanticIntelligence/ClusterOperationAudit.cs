using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Audit row for every admin operation that mutates cluster state — relabel,
/// merge, split, move-items, mark-outlier, recompute, resync, activate,
/// discard. Lets us replay history and prove who changed what.
/// </summary>
public sealed class ClusterOperationAudit
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// One of: relabel | merge | split | move | mark_outlier | recompute |
    /// resync | activate | discard. Free-form string rather than an enum so
    /// adding new operation kinds doesn't require a migration.
    /// </summary>
    [MaxLength(40)]
    [Required]
    public string Operation { get; set; } = "";

    /// <summary>
    /// AspNet user id of the admin who triggered the operation.
    /// </summary>
    [MaxLength(450)]
    [Required]
    public string ActorUserId { get; set; } = "";

    /// <summary>
    /// SemanticAnalysisResult.Id this operation targeted.
    /// </summary>
    public int AnalysisResultId { get; set; }

    /// <summary>
    /// ClusterKey before the operation (null for split's new children).
    /// </summary>
    [MaxLength(80)]
    public string? ClusterKeyBefore { get; set; }

    /// <summary>
    /// ClusterKey after the operation (null for merge's losing side, discard).
    /// </summary>
    [MaxLength(80)]
    public string? ClusterKeyAfter { get; set; }

    /// <summary>
    /// Number of cluster items affected. For relabel that's the cluster size;
    /// for move it's the moved-item count; for merge it's the moved member
    /// total; for split it's the partitioned size.
    /// </summary>
    public int ItemsAffected { get; set; }

    /// <summary>
    /// Operation-specific JSON payload. Captures before/after labels,
    /// algorithm + k for splits, target cluster for moves, etc.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string PayloadJson { get; set; } = "{}";

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
