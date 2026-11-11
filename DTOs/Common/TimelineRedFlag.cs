
namespace SailNexus.DTOs.Common;

public class TimelineRedFlag
{
    public string FlagType { get; set; } = "";

    public string Description { get; set; } = "";

    public string Severity { get; set; } = "";

    public List<string> TimelineInconsistencies { get; set; } = new();

    public string UrgencyPressure { get; set; } = "";
}