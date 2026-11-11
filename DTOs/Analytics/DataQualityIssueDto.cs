namespace SailNexus.DTOs.Analytics;

public class DataQualityIssueDto
{
    public int Id { get; set; }
    public int ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public IssueType Type { get; set; }
    public IssueSeverity Severity { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime DetectedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }
    public Dictionary<string, object> Details { get; set; } = new();
    public List<string> AffectedFields { get; set; } = new();
    public int AffectedRecords { get; set; }
}