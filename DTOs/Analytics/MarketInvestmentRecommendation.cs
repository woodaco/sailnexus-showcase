
namespace SailNexus.DTOs.Analytics;

public class MarketInvestmentRecommendation
{
    public string Recommendation { get; set; } = "";

    public decimal MaxRecommendedPrice { get; set; }

    public List<string> ReasonsForRecommendation { get; set; } = new();

    public List<string> DealKillers { get; set; } = new();

    public List<string> OpportunityFactors { get; set; } = new();

    public string InvestmentHorizon { get; set; } = "";

    public InvestmentRiskAssessment RiskAssessment { get; set; } = new();

    public ReturnProjection ReturnProjection { get; set; } = new();
}