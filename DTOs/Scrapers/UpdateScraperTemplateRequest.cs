namespace SailNexus.DTOs.Scrapers;

public class UpdateScraperTemplateRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? ConfigurationJson { get; set; }
    public string? IconUrl { get; set; }
    public string? Tags { get; set; }
    public TemplateDifficultyLevel? DifficultyLevel { get; set; }
    public bool? IsActive { get; set; }
    public List<TemplateParameterDto>? Parameters { get; set; }
    public string? PreviewUrl { get; set; }
    public string? DocumentationUrl { get; set; }
    public string? Version { get; set; }
    public List<string>? SupportedFeatures { get; set; }
}