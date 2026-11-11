namespace SailNexus.DTOs.Scrapers;

public class ScrapingFailureReport
{
    public required string FieldName { get; set; }
    public required string Selector { get; set; }
    public required string ErrorMessage { get; set; }
    public required string HtmlSnippet { get; set; }
    public string ErrorType { get; set; } = "ExtractionFailure";
}