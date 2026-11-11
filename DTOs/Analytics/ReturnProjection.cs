
namespace SailNexus.DTOs.Analytics;

public class ReturnProjection
{
    public decimal ExpectedAnnualReturn { get; set; }

    public decimal TotalCostOfOwnership { get; set; }

    public string BreakEvenTimeframe { get; set; } = "";

    public decimal BestCaseScenario { get; set; }

    public decimal WorstCaseScenario { get; set; }
}