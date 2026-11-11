namespace SailNexus.DTOs.Scrapers;

public class ValidationError
{
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string Selector { get; set; } = string.Empty;
    public ErrorSeverity Severity { get; set; } = ErrorSeverity.Medium;
}