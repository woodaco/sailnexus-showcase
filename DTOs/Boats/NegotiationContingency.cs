
namespace SailNexus.DTOs.Boats;

public class NegotiationContingency
{
    public string Contingency { get; set; } = "";

    public string Purpose { get; set; } = "";

    public List<string> Conditions { get; set; } = new();

    public string Timeframe { get; set; } = "";
}