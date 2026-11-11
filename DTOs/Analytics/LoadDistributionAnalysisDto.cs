namespace SailNexus.DTOs.Analytics;

public class LoadDistributionAnalysisDto
{
    public Dictionary<int, int> HourlyLoad { get; set; } = new(); // Hour -> ScraperCount
    public List<string> PeakHours { get; set; } = new();
    public List<string> OffPeakHours { get; set; } = new();
    public double LoadBalance { get; set; } // 0-100%
    public int TotalConcurrentScrapers { get; set; }
    public int MaxRecommendedConcurrent { get; set; }
}