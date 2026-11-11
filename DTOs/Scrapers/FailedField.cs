namespace SailNexus.DTOs.Scrapers;

public class FailedField
{
    public string FieldName { get; set; } = string.Empty;
    public string Selector { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string HtmlSnippet { get; set; } = string.Empty;
}