namespace SailNexus.DTOs.Analytics;

public class EmergingTrendDto
{
    public string TrendName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal GrowthRate { get; set; }
    public decimal Confidence { get; set; }
    public DateTime FirstDetected { get; set; }
    public List<string> AffectedMakes { get; set; } = new();
}