namespace SailNexus.DTOs.Scrapers;

public class ValidationRule
{
    public string FieldName { get; set; } = string.Empty;
    public ValidationType Type { get; set; } = ValidationType.Required;
    public string Pattern { get; set; } = string.Empty; // regex
    public object MinValue { get; set; } = "";
    public object MaxValue { get; set; } = "";
    public List<string> AllowedValues { get; set; } = new();
    public string ErrorMessage { get; set; } = string.Empty;
}