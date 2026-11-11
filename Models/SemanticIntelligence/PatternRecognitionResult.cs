using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents a pattern discovered by the pattern recognition system
/// </summary>
public class PatternRecognitionResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the semantic analysis that discovered this pattern
    /// </summary>
    public int SemanticAnalysisResultId { get; set; }
    [ForeignKey(nameof(SemanticAnalysisResultId))]
    public virtual SemanticAnalysisResult? SemanticAnalysisResult { get; set; }

    /// <summary>
    /// Pattern ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string PatternId { get; set; } = "";

    [MaxLength(200)]
    public string PatternName { get; set; } = "";

    /// <summary>
    /// Description of what this pattern represents
    /// </summary>
    [MaxLength(1000)]
    public string? PatternDescription { get; set; }

    /// <summary>
    /// Type of pattern (extraction, navigation, quality, temporal, market-based, etc.)
    /// </summary>
    [MaxLength(50)]
    public string PatternType { get; set; } = "";

    /// <summary>
    /// Category of the pattern (scraping, processing, validation, market, etc.)
    /// </summary>
    [MaxLength(50)]
    public string? PatternCategory { get; set; }

    /// <summary>
    /// Confidence score of the pattern (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Accuracy score of the pattern (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal? AccuracyScore { get; set; }

    /// <summary>
    /// Relevance score of the pattern (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal? RelevanceScore { get; set; }

    /// <summary>
    /// Frequency of occurrence
    /// </summary>
    public int Frequency { get; set; }

    /// <summary>
    /// Strength of the pattern (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal PatternStrength { get; set; }

    /// <summary>
    /// Business impact score (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal BusinessImpactScore { get; set; }

    /// <summary>
    /// Success rate when pattern is applied (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SuccessRate { get; set; }

    /// <summary>
    /// Pattern data as JSON (required by mapping)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string PatternDataJson { get; set; } = "";

    /// <summary>
    /// Features used for pattern recognition as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeaturesUsedJson { get; set; }

    /// <summary>
    /// Predictions made by the pattern as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? PredictionsJson { get; set; }

    /// <summary>
    /// Examples supporting this pattern as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExamplesJson { get; set; }

    /// <summary>
    /// Supporting evidence for the pattern as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? SupportingEvidenceJson { get; set; }

    /// <summary>
    /// Feature importance rankings as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeatureImportanceJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ImplementationRecommendationsJson { get; set; }

    /// <summary>
    /// When this pattern was discovered
    /// </summary>
    public DateTime DiscoveredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this pattern was recognized
    /// </summary>
    public DateTime RecognitionDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this pattern was last observed
    /// </summary>
    public DateTime? LastObservedAt { get; set; }

    /// <summary>
    /// Whether this pattern is currently active
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Pattern expiration date (if applicable)
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Additional pattern metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }
}
