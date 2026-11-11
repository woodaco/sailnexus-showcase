using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Archived semantic analysis results for long-term storage and historical reference.
/// Results are moved here from SemanticAnalysisResult after the configured retention period.
/// </summary>
public class ArchivedSemanticAnalysisResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Original ID from the main SemanticAnalysisResult table
    /// </summary>
    public int OriginalId { get; set; }

    /// <summary>
    /// Reference to the scraper run that generated this analysis.
    /// Nullable to mirror <see cref="SemanticAnalysisResult"/> — manual-trigger
    /// analyses are not tied to a scraper run.
    /// </summary>
    public int? ScraperRunId { get; set; }

    /// <summary>
    /// ID of the scraper configuration that was used.
    /// Nullable to mirror <see cref="SemanticAnalysisResult"/>.
    /// </summary>
    public int? ScraperId { get; set; }

    /// <summary>
    /// Analysis ID from the Python service (e.g., "cluster_123_456")
    /// </summary>
    [MaxLength(100)]
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Type of semantic analysis performed
    /// </summary>
    public SemanticAnalysisType AnalysisType { get; set; }

    /// <summary>
    /// Reference to the boat listing this analysis is for (optional)
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Reference to the user who requested this analysis (optional)
    /// </summary>
    public int? UserId { get; set; }

    /// <summary>
    /// Confidence score of the analysis (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Similarity score for the analysis (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal? SimilarityScore { get; set; }

    /// <summary>
    /// Result data as JSON (compressed for storage efficiency)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ResultData { get; set; }

    /// <summary>
    /// Category of the analysis
    /// </summary>
    [MaxLength(50)]
    public string? Category { get; set; }

    /// <summary>
    /// Tags for the analysis (comma-separated)
    /// </summary>
    [MaxLength(500)]
    public string? Tags { get; set; }

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Comma-separated list of components used in analysis
    /// </summary>
    [MaxLength(500)]
    public string ComponentsUsed { get; set; } = "";

    /// <summary>
    /// Summary of key insights from the analysis. Mirror of
    /// SemanticAnalysisResult.InsightsSummary — also nvarchar(max) so
    /// archiving a large analysis doesn't lose data.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? InsightsSummary { get; set; }

    /// <summary>
    /// Error message if analysis failed
    /// </summary>
    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Whether the analysis was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// When the original analysis was created
    /// </summary>
    public DateTime OriginalCreatedAt { get; set; }

    /// <summary>
    /// When this record was archived
    /// </summary>
    public DateTime ArchivedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Reason for archiving (e.g., "age_retention_policy", "manual", "storage_optimization")
    /// </summary>
    [MaxLength(100)]
    public string ArchiveReason { get; set; } = "age_retention_policy";

    /// <summary>
    /// When this archived record should be permanently deleted (null = never)
    /// </summary>
    public DateTime? PermanentDeletionDate { get; set; }

    /// <summary>
    /// Serialized metadata as JSON for compact storage
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }
}
