namespace SailNexus.DTOs.Analytics;

public class QualityBenchmarkDto
{
    public Dictionary<string, double> IndustryAverages { get; set; } = new();
    public Dictionary<string, double> TopPerformerAverages { get; set; } = new();
    public Dictionary<string, double> MinimumThresholds { get; set; } = new();
}