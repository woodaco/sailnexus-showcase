namespace SailNexus.DTOs.Scrapers;

public class TemplateValidationResult
{
    public bool IsValid { get; set; }
    public double SuccessRate { get; set; }
    public List<TemplateValidationError> Errors { get; set; } = new();
    public List<TemplateValidationWarning> Warnings { get; set; } = new();
    public TestResults TestResults { get; set; } = new();
    public List<FieldTestResult> FieldResults { get; set; } = new();
    public ScraperPerformanceMetrics Performance { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}