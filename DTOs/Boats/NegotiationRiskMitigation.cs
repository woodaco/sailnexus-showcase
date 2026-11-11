
namespace SailNexus.DTOs.Boats;

public class NegotiationRiskMitigation
{
    public List<NegotiationContingency> Contingencies { get; set; } = new();

    public List<ExitStrategy> ExitStrategies { get; set; } = new();

    public List<string> LegalProtections { get; set; } = new();

    public List<string> InsuranceConsiderations { get; set; } = new();

    public NegotiationRiskAssessment RiskAssessment { get; set; } = new();
}