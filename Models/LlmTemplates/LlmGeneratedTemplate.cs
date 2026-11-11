using SailNexus.Constants;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Entity Framework model for LLM-generated scraper templates with full lifecycle tracking
/// </summary>
[Table("LlmGeneratedTemplates")]
public class LlmGeneratedTemplate
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string TargetUrl { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Domain { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string WebsiteName { get; set; } = string.Empty;

    [Required]
    public string GeneratedTemplateJson { get; set; } = string.Empty;

    [Required]
    public string LlmAnalysisJson { get; set; } = string.Empty;

    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; } = 0.0m;

    public LlmTemplateStatus Status { get; set; } = LlmTemplateStatus.Generated;

    public int ValidationAttempts { get; set; } = 0;
    public int SuccessfulExtractions { get; set; } = 0;
    public int FailedExtractions { get; set; } = 0;

    [NotMapped]
    public decimal SuccessRate => ValidationAttempts > 0 ? (decimal)SuccessfulExtractions / ValidationAttempts : 0.0m;

    public string? LastValidationError { get; set; }
    public DateTime? LastValidatedAt { get; set; }
    public DateTime? LastSuccessfulExtractionAt { get; set; }

    [MaxLength(50)]
    public string LlmModel { get; set; } = LlmDefaults.ModelName;

    [MaxLength(20)]
    public string LlmVersion { get; set; } = "1.0";

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? GeneratedBy { get; set; }

    [MaxLength(450)]
    public string? CreatedBy { get; set; }

    [MaxLength(450)]
    public string? UpdatedBy { get; set; }

    public bool IsActive { get; set; } = true;
    public bool RequiresHumanReview { get; set; } = false;

    // Reference to base scraper template if promoted
    public int? PromotedToScraperTemplateId { get; set; }

    // Navigation properties
    public virtual ScraperTemplate? PromotedToScraperTemplate { get; set; }
    public virtual ICollection<LlmTemplateValidationResult> ValidationResults { get; set; } = new List<LlmTemplateValidationResult>();
    public virtual ICollection<LlmTemplateRefinement> Refinements { get; set; } = new List<LlmTemplateRefinement>();
    public virtual ICollection<ScraperConfiguration> CreatedScrapers { get; set; } = new List<ScraperConfiguration>();
}
