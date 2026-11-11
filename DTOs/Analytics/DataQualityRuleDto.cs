namespace SailNexus.DTOs.Analytics;

public class DataQualityRuleDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public RuleType Type { get; set; }
    public string Field { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public string ExpectedValue { get; set; } = string.Empty;
    public double Threshold { get; set; }
    public bool IsActive { get; set; }
    public RuleSeverity Severity { get; set; }
    public string Description { get; set; } = string.Empty;
}