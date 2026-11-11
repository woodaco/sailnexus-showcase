namespace SailNexus.DTOs.Analytics;

public class ValidationSummary
{
    public bool IsValid { get; set; }
    public double ValidationScore { get; set; } // 0-100
    public List<ValidationIssue> Issues { get; set; } = new();
    public Dictionary<string, bool> FieldValidation { get; set; } = new();
    public Dictionary<string, string> ValidationDetails { get; set; } = new();
    public DateTime ValidationTimestamp { get; set; } = DateTime.UtcNow;
    public string ValidationVersion { get; set; } = "1.0";
}

public class ValidationIssue
{
    public string FieldName { get; set; } = "";
    public string IssueType { get; set; } = "";
    public string Description { get; set; } = "";
    public string Severity { get; set; } = "";
    public string RecommendedAction { get; set; } = "";
}