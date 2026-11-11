namespace SailNexus.DTOs.Scrapers;

public class CreateScraperTemplateRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ConfigurationJson { get; set; } = string.Empty;
    public string? IconUrl { get; set; }
    public string? Tags { get; set; }
    public TemplateDifficultyLevel DifficultyLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public List<TemplateParameterDto> Parameters { get; set; } = new();
    public string? PreviewUrl { get; set; }
    public string? DocumentationUrl { get; set; }
    public string? Version { get; set; }
    public List<string> SupportedFeatures { get; set; } = new();
}