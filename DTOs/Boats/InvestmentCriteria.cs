namespace SailNexus.DTOs.Boats;

public class InvestmentCriteria
{
    public decimal TargetROI { get; set; }
    public int HoldingPeriod { get; set; } // years
    public string InvestmentGoal { get; set; } = ""; // appreciation, charter_income, personal_use
    public decimal RiskTolerance { get; set; }
    public bool ConsiderCharterPotential { get; set; }
}