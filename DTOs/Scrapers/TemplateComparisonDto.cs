namespace SailNexus.DTOs.Scrapers;

public class TemplateComparisonDto
{
    public List<ScraperTemplateDto> Templates { get; set; } = new();
    public List<string> CommonFeatures { get; set; } = new();
    public List<string> UniqueFeatures { get; set; } = new();
    public Dictionary<string, List<string>> FeatureComparison { get; set; } = new();
    public Dictionary<string, TemplateParameterDto> ParameterComparison { get; set; } = new();
}