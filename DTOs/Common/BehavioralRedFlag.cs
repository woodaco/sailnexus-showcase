
namespace SailNexus.DTOs.Common;

public class BehavioralRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> BehaviorPatterns { get; set; } = new();

    public string RiskAssessment { get; set; } = "";
}