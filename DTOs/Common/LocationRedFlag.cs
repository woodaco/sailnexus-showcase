
namespace SailNexus.DTOs.Common;

public class LocationRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> GeographicInconsistencies { get; set; } = new();

    public List<string> AccessibilityIssues { get; set; } = new();

    public List<string> JurisdictionConcerns { get; set; } = new();
}