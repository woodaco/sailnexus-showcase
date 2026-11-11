namespace SailNexus.DTOs.Analytics;

public class AnalyticsHealthMetricsDto
{
    public decimal SystemHealth { get; set; }
    public int ActiveModels { get; set; }
    public decimal AverageAccuracy { get; set; }
    public DateTime LastHealthCheck { get; set; }
    public List<string> HealthIssues { get; set; } = new();
    public Dictionary<string, decimal> ModelPerformance { get; set; } = new();
}