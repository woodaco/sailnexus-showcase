namespace SailNexus.DTOs.Scrapers;

public class ScrapingTriggerResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? JobId { get; set; }
    public string? SourceUrl { get; set; }
}