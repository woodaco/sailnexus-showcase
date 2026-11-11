namespace SailNexus.DTOs.Analytics;

public class QualityMetricDto
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public double Value { get; set; }
    public double Threshold { get; set; }
    public string Unit { get; set; } = string.Empty;
    public QualityStatus Status { get; set; }
    public string Description { get; set; } = string.Empty;
}