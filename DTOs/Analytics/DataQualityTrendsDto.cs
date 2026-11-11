namespace SailNexus.DTOs.Analytics;

public class DataQualityTrendsDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public List<DailyQualityDto> DailyMetrics { get; set; } = new();
    public TrendAnalysisDto Analysis { get; set; } = new();
}