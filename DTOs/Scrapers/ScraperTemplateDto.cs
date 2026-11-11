namespace SailNexus.DTOs.Scrapers;

public class ScraperTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ConfigurationJson { get; set; } = string.Empty;
    public string? IconUrl { get; set; }
    public string? Tags { get; set; }
    public TemplateDifficultyLevel DifficultyLevel { get; set; }
    public bool IsBuiltIn { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }
    public List<TemplateParameterDto> Parameters { get; set; } = new();
    public TemplateUsageStatsDto? UsageStats { get; set; }
    public string? PreviewUrl { get; set; }
    public string? DocumentationUrl { get; set; }
    public string? Version { get; set; }
    public List<string> SupportedFeatures { get; set; } = new();
}