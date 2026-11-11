namespace SailNexus.DTOs.Scrapers;

public class ScraperHeartbeatStatus
{
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime? LastHeartbeat { get; set; }
    public int? RunId { get; set; }
    public int ItemsScraped { get; set; }
    public bool IsStuck { get; set; }
}