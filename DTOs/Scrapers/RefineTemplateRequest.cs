namespace SailNexus.DTOs.Scrapers;

public class RefineTemplateRequest
{
    public required GeneratedScraperTemplate Template { get; set; }
    public required List<TemplateTestResult> TestResults { get; set; }
}