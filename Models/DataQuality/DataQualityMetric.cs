using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.DataQuality;

public class DataQualityMetric
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public required string EntityType { get; set; } // BoatListing, User, etc.

    [Required]
    public int EntityId { get; set; }

    [Required]
    [Column(TypeName = "decimal(5,2)")]
    public decimal QualityScore { get; set; } // 0-100

    [Column(TypeName = "decimal(5,2)")]
    public decimal? CompletenessScore { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? AccuracyScore { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? ConsistencyScore { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? TimelinessScore { get; set; }

    public DateTime LastEvaluated { get; set; } = DateTime.UtcNow;

    [Column(TypeName = "nvarchar(max)")]
    public string? Issues { get; set; } // JSON array of quality issues

    [Column(TypeName = "nvarchar(max)")]
    public string? Recommendations { get; set; } // JSON array of improvement suggestions

    public DateTime? NextEvaluationDue { get; set; }

    [MaxLength(100)]
    public string? EvaluatedBy { get; set; } // System, Manual, etc.

    public int Version { get; set; } = 1;
}
