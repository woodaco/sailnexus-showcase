namespace SailNexus.Models.Common;

public class SafetyRequirement
{
    public string RequirementType { get; set; } = "";
    public DateTime DueDate { get; set; }
    public string Authority { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsCompliant { get; set; }
}
