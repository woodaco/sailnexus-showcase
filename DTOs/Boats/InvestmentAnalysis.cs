namespace SailNexus.DTOs.Boats;

public class InvestmentAnalysis
{
    public decimal ProjectedAppreciation { get; set; }
    public decimal DepreciationRate { get; set; }
    public decimal ROIProjection { get; set; }
    public decimal LiquidityScore { get; set; } // How easy to sell
    public List<string> InvestmentPros { get; set; } = new();
    public List<string> InvestmentCons { get; set; } = new();
    public string InvestmentGrade { get; set; } = ""; // A, B, C, D, F
    public decimal HoldingPeriodRecommendation { get; set; } // years
    public List<string> ExitStrategies { get; set; } = new();
}