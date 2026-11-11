
namespace SailNexus.DTOs.Boats;

public class ScenarioOutcome
{
    public decimal FinalPrice { get; set; }

    public List<string> Concessions { get; set; } = new();

    public string Timeline { get; set; } = "";

    public List<string> Conditions { get; set; } = new();
}