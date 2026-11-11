#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Enrichment;

/// <summary>
/// A candidate match from sailboatdata.com for a given enrichment job. A job
/// may have many matches; the PersistenceStage (or moderator) selects one.
/// </summary>
public sealed class SailboatDataMatch
{
    [Key]
    public int Id { get; set; }

    public int BoatEnrichmentJobId { get; set; }
    public BoatEnrichmentJob? BoatEnrichmentJob { get; set; }

    [Required, MaxLength(200)]
    public string BoatName { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string SailboatDataUrl { get; set; } = string.Empty;

    [MaxLength(200)]
    public string SailboatDataSlug { get; set; } = string.Empty;

    public double ConfidenceScore { get; set; }

    [MaxLength(500)]
    public string? ConfidenceReason { get; set; }

    public int Rank { get; set; }

    // Hull dimensions (feet)
    public double? Loa { get; set; }
    public double? Lwl { get; set; }
    public double? Beam { get; set; }
    public double? Draft { get; set; }

    // Weights (pounds)
    public double? Displacement { get; set; }
    public double? Ballast { get; set; }

    // Sail area (square feet)
    public double? SailArea { get; set; }

    [MaxLength(100)] public string? HullType { get; set; }
    [MaxLength(100)] public string? RigType { get; set; }
    [MaxLength(100)] public string? Construction { get; set; }
    [MaxLength(200)] public string? Designer { get; set; }
    [MaxLength(200)] public string? Builder { get; set; }

    public int? YearIntroduced { get; set; }
    public int? YearDiscontinued { get; set; }

    // Sail plan (I, J, P, E) in feet
    public double? IMeasurement { get; set; }
    public double? JMeasurement { get; set; }
    public double? PMeasurement { get; set; }
    public double? EMeasurement { get; set; }
    public double? SailAreaFore { get; set; }
    public double? ForestayLength { get; set; }
    public double? MastHeight { get; set; }

    // Performance ratios
    public double? SailAreaDisplacementRatio { get; set; }
    public double? DisplacementLengthRatio { get; set; }
    public double? StiffnessNumber { get; set; }
    public double? KeelSailPlanRatio { get; set; }
    public double? BallastNumber { get; set; }
    public double? ComfortRatio { get; set; }

    // Accommodation
    public double? Headroom { get; set; }
    public int? WaterCapacity { get; set; }
    public int? FuelCapacity { get; set; }

    // Engine
    public int? EngineCount { get; set; }
    public int? EnginePower { get; set; }

    [MaxLength(100)] public string? EngineMake { get; set; }
    [MaxLength(50)] public string? EngineType { get; set; }

    [MaxLength(500)] public string? MainImageUrl { get; set; }
    [MaxLength(500)] public string? SailPlanImageUrl { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedSpecsJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ImageUrlsJson { get; set; }

    public int? DomCaptureId { get; set; }
    public SailboatDataDomCapture? DomCapture { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
