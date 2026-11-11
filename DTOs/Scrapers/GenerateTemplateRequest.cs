namespace SailNexus.DTOs.Scrapers;

public class GenerateTemplateRequest
{
    public required string Url { get; set; }
    public required string ScraperName { get; set; }
}