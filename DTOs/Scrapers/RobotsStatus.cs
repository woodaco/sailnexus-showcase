namespace SailNexus.DTOs.Scrapers;

public class RobotsStatus
{
    public bool IsAllowed { get; set; }
    public string Message { get; set; } = string.Empty;
    public int? CrawlDelaySeconds { get; set; }
}