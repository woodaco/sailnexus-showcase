using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Scrapers;

/// <summary>
/// Captures a single step in the extraction pipeline.
/// Each capture has multiple steps representing the full extraction flow.
/// </summary>
public class ExtractionPipelineStep
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The capture this step belongs to
    /// </summary>
    public int CaptureId { get; set; }

    /// <summary>
    /// Step number in the pipeline (1-13)
    /// </summary>
    public int StepNumber { get; set; }

    /// <summary>
    /// Name of the pipeline stage:
    /// url_input, html_fetch, content_analysis, content_cleaning,
    /// pattern_cache, semantic_classification, prompt_construction,
    /// llm_execution, json_repair, post_processing, validation,
    /// quality_assessment, final_output
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string StageName { get; set; } = string.Empty;

    /// <summary>
    /// When this step executed
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Duration of this step in milliseconds
    /// </summary>
    public double DurationMs { get; set; }

    /// <summary>
    /// Whether this step succeeded
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Error message if step failed
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? Error { get; set; }

    // ========== Input/Output Data ==========

    /// <summary>
    /// Input data for this step (JSON, compressed for large content)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? InputJson { get; set; }

    /// <summary>
    /// Output data from this step (JSON, compressed for large content)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? OutputJson { get; set; }

    /// <summary>
    /// Stage-specific metadata (JSON)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    // ========== Quick Filtering Fields ==========

    /// <summary>
    /// Key decision made at this stage (cache_hit, method_used, quality_level, etc.)
    /// </summary>
    [MaxLength(100)]
    public string? Decision { get; set; }

    /// <summary>
    /// Number of fields extracted (for extraction stages)
    /// </summary>
    public int? FieldCount { get; set; }

    /// <summary>
    /// Number of errors encountered
    /// </summary>
    public int? ErrorCount { get; set; }

    /// <summary>
    /// Number of warnings generated
    /// </summary>
    public int? WarningCount { get; set; }

    // ========== LLM-Specific Fields (for stages 7-9) ==========

    /// <summary>
    /// Model used for LLM execution
    /// </summary>
    [MaxLength(100)]
    public string? LlmModel { get; set; }

    /// <summary>
    /// Token count for LLM request/response
    /// </summary>
    public int? TokenCount { get; set; }

    /// <summary>
    /// JSON repair method used (direct, basic_cleanup, nuclear, etc.)
    /// </summary>
    [MaxLength(50)]
    public string? RepairMethodUsed { get; set; }

    /// <summary>
    /// Repair notes describing what was fixed
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RepairNotesJson { get; set; }

    // ========== Validation-Specific Fields (for stage 11) ==========

    /// <summary>
    /// Validation errors as JSON array
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ValidationErrorsJson { get; set; }

    /// <summary>
    /// Validation warnings as JSON array
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ValidationWarningsJson { get; set; }

    // ========== Quality-Specific Fields (for stage 12) ==========

    /// <summary>
    /// Completeness score (0.0-1.0)
    /// </summary>
    public double? CompletenessScore { get; set; }

    /// <summary>
    /// Semantic relevance score (0.0-1.0)
    /// </summary>
    public double? SemanticRelevanceScore { get; set; }

    /// <summary>
    /// Schema compliance score (0.0-1.0)
    /// </summary>
    public double? SchemaComplianceScore { get; set; }

    /// <summary>
    /// Content accuracy score (0.0-1.0)
    /// </summary>
    public double? ContentAccuracyScore { get; set; }

    /// <summary>
    /// Extraction confidence score (0.0-1.0)
    /// </summary>
    public double? ExtractionConfidenceScore { get; set; }

    // ========== Navigation ==========

    /// <summary>
    /// Navigation to parent capture
    /// </summary>
    [ForeignKey(nameof(CaptureId))]
    public virtual ExtractionPipelineCapture? Capture { get; set; }
}
