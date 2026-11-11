
namespace SailNexus.DTOs.Boats;

public class NegotiationPhaseDetail
{
    public string PhaseName { get; set; } = "";

    public List<string> Objectives { get; set; } = new();

    public List<string> Tactics { get; set; } = new();

    public string ExpectedOutcome { get; set; } = "";

    public List<string> NextPhaseConditions { get; set; } = new();

    public string Duration { get; set; } = "";

    public List<string> KeyDecisionPoints { get; set; } = new();
}