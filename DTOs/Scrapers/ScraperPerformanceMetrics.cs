namespace SailNexus.DTOs.Scrapers;

public class ScraperPerformanceMetrics
{
    public double AveragePageLoadTime { get; set; }
    public double AverageExtractionTime { get; set; }
    public double ItemsPerSecond { get; set; }
    public int MemoryUsageMB { get; set; }
    public double ErrorRate { get; set; }
}