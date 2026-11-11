
namespace SailNexus.DTOs.Boats;

public class NegotiationRiskAssessment
{
    public string OverallRisk { get; set; } = "";

    public List<SpecificRisk> SpecificRisks { get; set; } = new();

    public List<string> MitigationStrategies { get; set; } = new();
}