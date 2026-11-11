using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Audit row for every semantic-configuration mutation: PUT /configuration
/// edits, admin-driven reclusters, and (future) automated tuning runs. Captures
/// who, what, when, and whether the action succeeded so config drift is
/// traceable rather than implied by entity-timestamp archaeology.
/// </summary>
public class SemanticConfigChangeAudit
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// ASP.NET Identity user id (string GUID) of the actor. Null for system jobs.
    /// </summary>
    [MaxLength(450)]
    public string? UserId { get; set; }

    /// <summary>
    /// "Configuration" for /configuration PUT edits. "Recluster" for admin-driven
    /// reclustering runs.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ChangeType { get; set; } = "";

    /// <summary>
    /// Serialized request payload (full body, redacted of any secrets). Stored
    /// as JSON for forensic readability without a join.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string PayloadJson { get; set; } = "{}";

    /// <summary>
    /// Optional analysis id this audit row produced (only set on Recluster).
    /// </summary>
    [MaxLength(100)]
    public string? ResultingAnalysisId { get; set; }

    public bool Success { get; set; } = true;

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
