namespace SailNexus.DTOs.Scrapers;

public class TemplateValidationWarning
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
}