
namespace SailNexus.DTOs.Boats;

public class ExitStrategy
{
    public string Scenario { get; set; } = "";

    public string Action { get; set; } = "";

    public List<string> Conditions { get; set; } = new();

    public List<string> Consequences { get; set; } = new();
}