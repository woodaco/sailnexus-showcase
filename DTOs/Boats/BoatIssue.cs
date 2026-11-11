
namespace SailNexus.DTOs.Boats;

public class BoatIssue
{
    public string IssueType { get; set; } = "";

    public string Description { get; set; } = "";

    public decimal RepairCost { get; set; }

    public string Urgency { get; set; } = "";

    public decimal NegotiationValue { get; set; }
}