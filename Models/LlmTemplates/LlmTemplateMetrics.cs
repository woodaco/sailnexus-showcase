using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Tracks performance metrics for LLM template generation
/// </summary>
[Table("LlmTemplateMetrics")]
public class LlmTemplateMetrics
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [ForeignKey("LlmGeneratedTemplate")]
    public int? LlmTemplateId { get; set; }

    [MaxLength(100)]
    public string Domain { get; set; } = string.Empty;

    public DateTime MetricDate { get; set; } = DateTime.UtcNow.Date;

    // Generation metrics
    public int TemplatesGenerated { get; set; } = 0;
    public int TemplatesValidated { get; set; } = 0;
    public int TemplatesPromoted { get; set; } = 0;
    public int TemplatesRefined { get; set; } = 0;

    // Success metrics
    public int SuccessfulExtractions { get; set; } = 0;
    public int FailedExtractions { get; set; } = 0;
    public int TotalListingsExtracted { get; set; } = 0;

    [Column(TypeName = "decimal(5,4)")]
    public decimal AverageConfidenceScore { get; set; } = 0.0m;

    [Column(TypeName = "decimal(5,4)")]
    public decimal AverageDataQuality { get; set; } = 0.0m;

    // Performance metrics
    public TimeSpan AverageGenerationTime { get; set; }
    public TimeSpan AverageValidationTime { get; set; }
    public TimeSpan AverageExtractionTime { get; set; }

    // Error tracking
    public string? CommonErrors { get; set; } // JSON array of frequent errors
    public string? ImprovementSuggestions { get; set; } // JSON array of suggestions

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual LlmGeneratedTemplate? LlmGeneratedTemplate { get; set; }
}
