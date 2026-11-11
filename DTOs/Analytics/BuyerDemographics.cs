
namespace SailNexus.DTOs.Analytics;

public class BuyerDemographics
{
    public string PrimaryAgeGroup { get; set; } = "";

    public string ExperienceLevel { get; set; } = "";

    public List<string> IntendedUse { get; set; } = new();

    public string BudgetRange { get; set; } = "";

    public List<string> GeographicDistribution { get; set; } = new();
}