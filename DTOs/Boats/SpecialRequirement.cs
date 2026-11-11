
namespace SailNexus.DTOs.Boats;

public class SpecialRequirement
{
    public string Type { get; set; } = "";

    public string Description { get; set; } = "";

    public string Priority { get; set; } = "";

    public List<string> Alternatives { get; set; } = new();
}