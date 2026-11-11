namespace SailNexus.DTOs.Scrapers;

public class ExtractionConfiguration
{
    public string Container { get; set; } = string.Empty;
    public Dictionary<string, FieldExtractor> Fields { get; set; } = new();
    public PaginationConfig Pagination { get; set; } = new();
    public List<string> IgnoreSelectors { get; set; } = new(); // ads, banners, etc.
    public Dictionary<string, string> CustomTransforms { get; set; } = new();
}