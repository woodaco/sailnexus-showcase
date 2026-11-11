namespace SailNexus.DTOs.Analytics;

public class ComplianceResult
{
    public bool IsCompliant { get; set; }
    public double ComplianceScore { get; set; } // 0-100
    public List<ComplianceCheck> Checks { get; set; } = new();
    public Dictionary<string, bool> StandardsCompliance { get; set; } = new();
    public List<string> Violations { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public DateTime AssessmentDate { get; set; } = DateTime.UtcNow;
    public string ComplianceVersion { get; set; } = "1.0";
}

public class ComplianceCheck
{
    public string CheckName { get; set; } = "";
    public string Standard { get; set; } = "";
    public bool Passed { get; set; }
    public string Description { get; set; } = "";
    public string RequiredAction { get; set; } = "";
    public string Severity { get; set; } = "";
}