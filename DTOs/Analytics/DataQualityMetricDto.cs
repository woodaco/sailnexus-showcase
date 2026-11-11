namespace SailNexus.DTOs.Analytics;

public class DataQualityMetricDto
{
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public Dictionary<string, double> Metrics { get; set; } = new();
}