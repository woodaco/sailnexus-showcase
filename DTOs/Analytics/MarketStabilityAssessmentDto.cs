namespace SailNexus.DTOs.Analytics;

public class MarketStabilityAssessmentDto
{
    public string Region { get; set; } = string.Empty;
    public string StabilityLevel { get; set; } = string.Empty;
    public decimal StabilityScore { get; set; }
    public List<string> DestabilizingFactors { get; set; } = new();
    public List<string> StabilizingFactors { get; set; } = new();
    public string Outlook { get; set; } = string.Empty;
}