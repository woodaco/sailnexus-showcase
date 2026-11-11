
namespace SailNexus.DTOs.Boats;

public class SearchConstraint
{
    public string Type { get; set; } = "";

    public string Description { get; set; } = "";

    public List<string> Workarounds { get; set; } = new();

    public string Impact { get; set; } = "";
}