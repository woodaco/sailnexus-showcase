namespace SailNexus.Models.Common;

public class DocumentationScore
{
    public decimal OverallScore { get; set; }
    public decimal MaintenanceScore { get; set; }
    public decimal ComplianceScore { get; set; }
    public decimal HistoryScore { get; set; }
    public decimal InsuranceScore { get; set; }
    public List<string> Strengths { get; set; } = new();
    public List<string> Weaknesses { get; set; } = new();
    public string Summary { get; set; } = "";
}
