
namespace SailNexus.DTOs.Boats;

public class NegotiationContingencyPlan
{
    public string Scenario { get; set; } = "";

    public string Response { get; set; } = "";

    public List<string> Tactics { get; set; } = new();

    public string ExitStrategy { get; set; } = "";

    public string Probability { get; set; } = "";

    public List<string> Preparation { get; set; } = new();
}