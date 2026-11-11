namespace SailNexus.DTOs.Analytics;

public class DataQualityIssueSummary
{
    public string Type { get; set; } = string.Empty;
    public int Count { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}