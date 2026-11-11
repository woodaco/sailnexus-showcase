namespace SailNexus.DTOs.Analytics;

public class ScraperPerformance
{
    public int ScraperConfigurationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double ResponseTime { get; set; }
    public int Throughput { get; set; }
    public double ErrorRate { get; set; }
    public string Status { get; set; } = string.Empty;
}