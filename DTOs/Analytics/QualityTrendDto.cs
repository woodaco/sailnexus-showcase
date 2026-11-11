namespace SailNexus.DTOs.Analytics;

public class QualityTrendDto
{
    public string MetricName { get; set; } = string.Empty;
    public TrendDirection Direction { get; set; }
    public double ChangePercentage { get; set; }
    public string Period { get; set; } = string.Empty;
}