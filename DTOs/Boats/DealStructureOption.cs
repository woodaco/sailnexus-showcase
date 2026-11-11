
namespace SailNexus.DTOs.Boats;

public class DealStructureOption
{
    public string StructureType { get; set; } = "";

    public string Description { get; set; } = "";

    public List<string> Advantages { get; set; } = new();

    public List<string> Disadvantages { get; set; } = new();

    public string Feasibility { get; set; } = "";
}