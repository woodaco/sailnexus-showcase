namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Real-time scraper metrics for SignalR
/// </summary>
public class ScraperMetricsDto
{
    public int ScraperConfigurationId { get; set; }
    public DateTime Timestamp { get; set; }
    public double CpuUsage { get; set; }
    public double MemoryUsage { get; set; }
    public int ActiveRequests { get; set; }
    public double RequestsPerMinute { get; set; }
    public double AverageResponseTime { get; set; }
    public int ErrorsPerMinute { get; set; }
}