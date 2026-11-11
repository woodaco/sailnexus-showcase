
namespace SailNexus.DTOs.Boats;

public class TalkingPoint
{
    public string Point { get; set; } = "";

    public string Context { get; set; } = "";

    public List<string> SupportingEvidence { get; set; } = new();

    public string Timing { get; set; } = "";

    public string ExpectedResponse { get; set; } = "";
}