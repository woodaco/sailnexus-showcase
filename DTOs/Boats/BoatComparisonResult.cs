namespace SailNexus.DTOs.Boats;

public class BoatComparisonResult
{
    public List<BoatDto> Boats { get; set; } = new();
    public Dictionary<string, ComparisonMetric> Metrics { get; set; } = new();
    public string ComparisonAnalysis { get; set; } = "";
    public string RecommendedChoice { get; set; } = "";
    public DateTime GeneratedAt { get; set; }
}