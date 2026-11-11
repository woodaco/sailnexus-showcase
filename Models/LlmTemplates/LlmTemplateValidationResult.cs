using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Tracks validation attempts and results for LLM templates
/// </summary>
[Table("LlmTemplateValidationResults")]
public class LlmTemplateValidationResult
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [ForeignKey("LlmGeneratedTemplate")]
    public int LlmTemplateId { get; set; }

    public DateTime ValidatedAt { get; set; } = DateTime.UtcNow;

    public bool WasSuccessful { get; set; }

    public int ExtractedListingCount { get; set; } = 0;

    [Column(TypeName = "decimal(5,4)")]
    public decimal DataQualityScore { get; set; } = 0.0m;

    public string? ValidationError { get; set; }
    public string? ExtractedSampleJson { get; set; }
    public string? ValidationDetails { get; set; }

    [MaxLength(100)]
    public string TestUrl { get; set; } = string.Empty;

    [MaxLength(50)]
    public string ValidationType { get; set; } = "automated";

    [MaxLength(450)]
    public string? ValidatedBy { get; set; }

    public TimeSpan ProcessingDuration { get; set; }

    // Navigation properties
    public virtual LlmGeneratedTemplate LlmGeneratedTemplate { get; set; } = null!;
}
