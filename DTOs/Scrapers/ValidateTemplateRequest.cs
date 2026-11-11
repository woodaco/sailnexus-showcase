namespace SailNexus.DTOs.Scrapers;

public class ValidateTemplateRequest
{
    public required GeneratedScraperTemplate Template { get; set; }
    public required string TestUrl { get; set; }
}