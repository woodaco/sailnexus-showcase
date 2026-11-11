
namespace SailNexus.DTOs.Boats;

public class ResearchTask
{
    public string Task { get; set; } = "";

    public List<string> Sources { get; set; } = new();

    public string Priority { get; set; } = "";

    public string TimeRequired { get; set; } = "";
}