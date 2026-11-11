namespace SailNexus.DTOs.Scrapers;

public class ExtractionSchema
{
    public string Container { get; set; } = string.Empty;
    public Dictionary<string, FieldSelector> Fields { get; set; } = new();
    public List<string> RequiredFields { get; set; } = new();
    public List<string> OptionalFields { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}