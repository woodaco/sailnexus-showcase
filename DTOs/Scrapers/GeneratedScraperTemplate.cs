namespace SailNexus.DTOs.Scrapers;

public class GeneratedScraperTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string TargetDomain { get; set; } = string.Empty;

    // Core extraction configuration
    public ExtractionConfiguration ExtractionConfig { get; set; } = new();
    public Dictionary<string, FieldExtractor> Fields => ExtractionConfig?.Fields ?? new();

    // Scraping behavior settings
    public ScrapingBehavior Behavior { get; set; } = new();

    // Quality and validation rules
    public QualityRules Quality { get; set; } = new();

    // Generated metadata
    public TemplateMetadata Metadata { get; set; } = new();

    // Pagination configuration
    public PaginationConfig Pagination { get; set; } = new();
}