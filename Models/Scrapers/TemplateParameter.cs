namespace SailNexus.Models.Scrapers;

public class TemplateParameter
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = "string"; // string, int, bool, url, etc.
    public bool IsRequired { get; set; }
    public string? DefaultValue { get; set; }
    public string? ValidationRegex { get; set; }
    public string? ValidationMessage { get; set; }
    public int? MinValue { get; set; }
    public int? MaxValue { get; set; }
    public List<string>? AllowedValues { get; set; }
    public string? HelpText { get; set; }
    public int DisplayOrder { get; set; }
    public string? Group { get; set; }
    public bool IsAdvanced { get; set; }
    public string? PlaceholderText { get; set; }
}
