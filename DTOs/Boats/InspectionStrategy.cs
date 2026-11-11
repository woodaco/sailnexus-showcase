
namespace SailNexus.DTOs.Boats;

public class InspectionStrategy
{
    public string InspectionType { get; set; } = "";

    public string Timing { get; set; } = "";

    public List<string> FocusAreas { get; set; } = new();

    public string ContingencyPlan { get; set; } = "";

    public decimal EstimatedCost { get; set; }
}