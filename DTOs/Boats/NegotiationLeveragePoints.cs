
namespace SailNexus.DTOs.Boats;

public class NegotiationLeveragePoints
{
    public List<PriceJustification> PriceJustifications { get; set; } = new();

    public List<string> MarketConditions { get; set; } = new();

    public List<BoatIssue> BoatSpecificIssues { get; set; } = new();

    public List<string> TimingAdvantages { get; set; } = new();

    public List<CompetitiveOption> CompetitiveOptions { get; set; } = new();

    public SellerMotivationAnalysis SellerMotivation { get; set; } = new();

    public List<string> BuyerAdvantages { get; set; } = new();
}