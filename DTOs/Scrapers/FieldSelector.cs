namespace SailNexus.DTOs.Scrapers;

public class FieldSelector
{
    public string Selector { get; set; } = string.Empty;
    public string Attribute { get; set; } = "textContent";
    public string DataType { get; set; } = "text";
    public List<string> Fallbacks { get; set; } = new();
    public string Transform { get; set; } = string.Empty; // regex or transform function
    public bool IsRequired { get; set; }
    public string DefaultValue { get; set; } = string.Empty;
}