
namespace SailNexus.DTOs.Boats;

public class SellerMotivationAnalysis
{
    public string MotivationType { get; set; } = "";

    public string UrgencyLevel { get; set; } = "";

    public List<string> Indicators { get; set; } = new();

    public List<string> TimeConstraints { get; set; } = new();

    public List<string> LeverageOpportunities { get; set; } = new();
}