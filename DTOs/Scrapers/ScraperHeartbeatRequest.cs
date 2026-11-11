namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Request DTO for scraper heartbeat updates
/// </summary>
public class ScraperHeartbeatRequest
{
    public int ScraperId { get; set; }
    public DateTime Timestamp { get; set; }
    public int? RunId { get; set; }
    public Dictionary<string, object>? Details { get; set; }
}