namespace SailNexus.DTOs.Scrapers;

public class FieldExtractor
{
    public string Name { get; set; } = string.Empty; // Add Name property
    public string Selector { get; set; } = string.Empty;
    public string Attribute { get; set; } = "textContent";
    public string DataType { get; set; } = "text";
    public string ExtractionMethod { get; set; } = "textContent";
    public List<string> Fallbacks { get; set; } = new();
    public List<string> AlternativeSelectors { get; set; } = new();
    public string Regex { get; set; } = string.Empty;
    public string DefaultValue { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsRequired { get; set; }
    public bool IsArray { get; set; } = false;
    public string Separator { get; set; } = ",";
    public Dictionary<string, string> Mapping { get; set; } = new(); // value mappings
    public ValidationRule? ValidationRule { get; set; }
}