using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Scrapers;

[Table("ScraperTemplates")]
public class ScraperTemplate
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;


    [MaxLength(2000)]
    public string? TargetUrl { get; set; }

    [Required]
    public string ConfigurationJson { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? IconUrl { get; set; }

    [MaxLength(255)]
    public string? Tags { get; set; }

    public TemplateDifficultyLevel DifficultyLevel { get; set; }

    public bool IsBuiltIn { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? CreatedBy { get; set; }

    [MaxLength(450)]
    public string? UpdatedBy { get; set; }

    [MaxLength(255)]
    public string? PreviewUrl { get; set; }

    [MaxLength(255)]
    public string? DocumentationUrl { get; set; }

    [MaxLength(20)]
    public string? Version { get; set; }

    public string? SupportedFeatures { get; set; }

    [NotMapped]
    public List<string> SupportedFeaturesList
    {
        get => string.IsNullOrEmpty(SupportedFeatures) ? new List<string>() : SupportedFeatures.Split(',').ToList();
        set => SupportedFeatures = string.Join(",", value);
    }

    public string ParametersJson { get; set; } = "[]";

    // Navigation properties
    public virtual ICollection<ScraperTemplateParameter> Parameters { get; set; } = new List<ScraperTemplateParameter>();
    public virtual ICollection<ScraperConfiguration> CreatedScrapers { get; set; } = new List<ScraperConfiguration>();
}

[Table("ScraperTemplateParameters")]
public class ScraperTemplateParameter
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [ForeignKey("ScraperTemplate")]
    public int ScraperTemplateId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(150)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public ParameterType Type { get; set; }

    public bool IsRequired { get; set; }

    public string? DefaultValue { get; set; }

    public string? ValidationRegex { get; set; }

    public string? ValidationMessage { get; set; }

    public int? MinValue { get; set; }

    public int? MaxValue { get; set; }

    public string? AllowedValues { get; set; }

    [NotMapped]
    public List<string> AllowedValuesList
    {
        get => string.IsNullOrEmpty(AllowedValues) ? new List<string>() : AllowedValues.Split(',').ToList();
        set => AllowedValues = string.Join(",", value);
    }

    public string? HelpText { get; set; }

    public int DisplayOrder { get; set; }

    [MaxLength(50)]
    public string? Group { get; set; }

    public bool IsAdvanced { get; set; }

    [MaxLength(200)]
    public string? PlaceholderText { get; set; }

    // Navigation properties
    public virtual ScraperTemplate ScraperTemplate { get; set; } = null!;
}
