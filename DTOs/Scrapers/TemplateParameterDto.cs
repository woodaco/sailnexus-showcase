using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Scrapers;

public class TemplateParameterDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ParameterType Type { get; set; }
    public bool IsRequired { get; set; }
    public string? DefaultValue { get; set; }
    public string? ValidationRegex { get; set; }
    public string? ValidationMessage { get; set; }
    public int? MinValue { get; set; }
    public int? MaxValue { get; set; }
    public List<string> AllowedValues { get; set; } = new();
    public string? HelpText { get; set; }
    public int DisplayOrder { get; set; }
    public string? Group { get; set; }
    public bool IsAdvanced { get; set; }
    public string? PlaceholderText { get; set; }
}