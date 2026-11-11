namespace SailNexus.DTOs.Analytics;

public class DataQualityIssue
{
    public string IssueId { get; set; } = "";
    public string IssueType { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Field { get; set; } = "";
    public string Description { get; set; } = "";
    public string CurrentValue { get; set; } = "";
    public string ExpectedValue { get; set; } = "";
    public string RecommendedAction { get; set; } = "";
    public double Impact { get; set; }
    public bool AutoResolvable { get; set; }
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> Metadata { get; set; } = new();
}