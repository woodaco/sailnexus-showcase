namespace SailNexus.DTOs.Scrapers;

public class ScraperPerformanceTrendDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public List<DailyPerformanceDto> DailyStats { get; set; } = new();
}