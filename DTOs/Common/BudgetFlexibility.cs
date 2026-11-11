
namespace SailNexus.DTOs.Common;

public class BudgetFlexibility
{
    public string Flexibility { get; set; } = ""; // Strict, Moderate, Flexible

    public decimal? StretchBudget { get; set; }

    public List<string> FinancingConsiderations { get; set; } = new();

    public string HiddenCostTolerance { get; set; } = "";
}