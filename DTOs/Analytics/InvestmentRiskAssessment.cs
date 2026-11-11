
namespace SailNexus.DTOs.Analytics;

public class InvestmentRiskAssessment
{
    public string OverallRisk { get; set; } = "";

    public string MarketRisk { get; set; } = "";

    public string LiquidityRisk { get; set; } = "";

    public string MaintenanceRisk { get; set; } = "";

    public string ObsolescenceRisk { get; set; } = "";

    public List<string> MitigationStrategies { get; set; } = new();
}