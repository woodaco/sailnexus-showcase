namespace SailNexus.DTOs.Scrapers;

public class LlmDataExtractionRequest
{
    public string Html { get; set; } = "";
    public string ExtractionTemplate { get; set; } = "";
}