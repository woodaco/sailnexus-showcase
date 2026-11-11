#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Enrichment;

/// <summary>
/// Caches approved make/model to sailboatdata.com URL mappings. Once a boat
/// model is enriched and approved, future listings with the same make/model
/// reuse this mapping without another search/review cycle.
/// </summary>
public sealed class ApprovedBoatMapping
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string MakeNormalized { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ModelNormalized { get; set; } = string.Empty;

    [Required, MaxLength(250)]
    public string LookupKey { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string MakeOriginal { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ModelOriginal { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string SailboatDataUrl { get; set; } = string.Empty;

    [MaxLength(200)]
    public string SailboatDataSlug { get; set; } = string.Empty;

    [MaxLength(200)]
    public string SailboatDataName { get; set; } = string.Empty;

    [Column(TypeName = "nvarchar(max)")]
    public string? CachedSpecsJson { get; set; }

    public DateTime? SpecsCachedAt { get; set; }
    public int SpecsCacheHours { get; set; } = 720;

    [NotMapped]
    public bool IsCacheValid =>
        SpecsCachedAt.HasValue &&
        DateTime.UtcNow < SpecsCachedAt.Value.AddHours(SpecsCacheHours);

    public double ConfidenceScore { get; set; }
    public bool IsVerified { get; set; }
    public bool IsActive { get; set; } = true;

    public int TimesUsed { get; set; }
    public DateTime? LastUsedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CreatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    /// <summary>FK to the enrichment job that produced this mapping.</summary>
    public int? SourceJobId { get; set; }
    public BoatEnrichmentJob? SourceJob { get; set; }

    [MaxLength(50)]
    public string CreationMethod { get; set; } = "moderator_approved";

    [ForeignKey(nameof(CreatedByUserId))]
    public User? CreatedByUser { get; set; }
}
