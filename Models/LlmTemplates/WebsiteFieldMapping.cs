using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Detailed field-level mapping results for sailboat listing extraction
/// </summary>
[Table("WebsiteFieldMappings")]
public class WebsiteFieldMapping
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [ForeignKey("WebsiteAnalysis")]
    public int WebsiteAnalysisId { get; set; }

    [Required]
    [MaxLength(50)]
    public string SailboatField { get; set; } = string.Empty; // title, price, make, model, etc.

    [Required]
    public string CssSelector { get; set; } = string.Empty;

    public string? AlternativeSelectors { get; set; } // JSON array of backup selectors

    [Column(TypeName = "decimal(5,4)")]
    public decimal FieldConfidenceScore { get; set; } = 0.0m;

    [MaxLength(50)]
    public string ExtractionMethod { get; set; } = "text"; // text, attribute, html, regex

    public string? ExtractionPattern { get; set; } // regex or other extraction pattern
    public string? AttributeName { get; set; } // if extracting from attribute

    [MaxLength(50)]
    public string DataType { get; set; } = "string"; // string, decimal, int, date, bool

    public string? ValidationRules { get; set; } // JSON for validation
    public string? TransformationRules { get; set; } // JSON for data transformation

    public bool IsRequired { get; set; } = true;
    public bool IsReliable { get; set; } = true;

    public int SuccessfulExtractions { get; set; } = 0;
    public int TotalExtractionAttempts { get; set; } = 0;

    [Column(TypeName = "decimal(5,4)")]
    [NotMapped]
    public decimal FieldSuccessRate => TotalExtractionAttempts > 0 ? (decimal)SuccessfulExtractions / TotalExtractionAttempts : 0.0m;

    public string? LastExtractedValue { get; set; }
    public DateTime? LastSuccessfulExtractionAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual WebsiteAnalysis WebsiteAnalysis { get; set; } = null!;
}
