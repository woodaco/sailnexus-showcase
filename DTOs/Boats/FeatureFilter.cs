
namespace SailNexus.DTOs.Boats;

public class FeatureFilter
{
    public string Feature { get; set; } = "";

    public string Importance { get; set; } = ""; // Required, Preferred, Nice-to-have

    public List<string> SpecificRequirements { get; set; } = new();
}