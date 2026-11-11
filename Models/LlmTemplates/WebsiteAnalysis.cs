using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Constants;

namespace SailNexus.Models.LlmTemplates;

/// <summary>
/// Persistent storage for LLM website structure analysis results
/// </summary>
[Table("WebsiteAnalyses")]
public class WebsiteAnalysis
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

    [MaxLength(50)]
    public string WebsiteType { get; set; } = "sailboat_marketplace";

    [Required]
    public string StructuralAnalysisJson { get; set; } = string.Empty;

    [Required]
    public string ExtractedSampleDataJson { get; set; } = string.Empty;

    public string? DetectedTechnologies { get; set; }
    public string? AntiScrapingMeasures { get; set; }
    public string? PaginationPatterns { get; set; }
    public string? SearchFormAnalysis { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal AnalysisConfidenceScore { get; set; } = 0.0m;

    public int DetectedListingCount { get; set; } = 0;
    public int SuccessfulFieldExtractions { get; set; } = 0;
    public int TotalFieldAttempts { get; set; } = 0;

    [Column(TypeName = "decimal(5,4)")]
    [NotMapped]
    public decimal ExtractionSuccessRate => TotalFieldAttempts > 0 ? (decimal)SuccessfulFieldExtractions / TotalFieldAttempts : 0.0m;

    public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastReanalyzedAt { get; set; }

    [MaxLength(50)]
    public string LlmModel { get; set; } = LlmDefaults.ModelName;

    public bool RequiresReanalysis { get; set; } = false;
    public string? ReanalysisReason { get; set; }

    public int ReanalysisCount { get; set; } = 0;

    [MaxLength(450)]
    public string? AnalyzedBy { get; set; }

    // Website characteristics for template optimization
    public bool IsJavaScriptHeavy { get; set; } = false;
    public bool RequiresBrowserRendering { get; set; } = false;
    public bool HasDynamicContent { get; set; } = false;
    public bool HasLazyLoading { get; set; } = false;
    public bool RequiresAuthentication { get; set; } = false;

    [MaxLength(50)]
    public string? PreferredScrapingMethod { get; set; }

    public int RecommendedDelayMs { get; set; } = 2000;
    public int RecommendedRetries { get; set; } = 3;

    // Navigation properties
    public virtual ICollection<LlmGeneratedTemplate> GeneratedTemplates { get; set; } = new List<LlmGeneratedTemplate>();
    public virtual ICollection<WebsiteFieldMapping> FieldMappings { get; set; } = new List<WebsiteFieldMapping>();
}
