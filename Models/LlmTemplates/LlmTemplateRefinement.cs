using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Tracks iterative improvements to LLM templates
/// </summary>
[Table("LlmTemplateRefinements")]
public class LlmTemplateRefinement
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [ForeignKey("LlmGeneratedTemplate")]
    public int LlmTemplateId { get; set; }

    public int RefinementIteration { get; set; }

    public DateTime RefinedAt { get; set; } = DateTime.UtcNow;

    [Required]
    public string PreviousTemplateJson { get; set; } = string.Empty;

    [Required]
    public string RefinedTemplateJson { get; set; } = string.Empty;

    [Required]
    public string RefinementReason { get; set; } = string.Empty;

    public string? FailurePatterns { get; set; }
    public string? ImprovementsSummary { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal PreviousConfidenceScore { get; set; } = 0.0m;

    [Column(TypeName = "decimal(5,4)")]
    public decimal NewConfidenceScore { get; set; } = 0.0m;

    [NotMapped]
    public decimal ImprovementDelta => NewConfidenceScore - PreviousConfidenceScore;

    [MaxLength(50)]
    public string RefinementMethod { get; set; } = "llm_analysis";

    [MaxLength(450)]
    public string? RefinedBy { get; set; }

    // Navigation properties
    public virtual LlmGeneratedTemplate LlmGeneratedTemplate { get; set; } = null!;
}
