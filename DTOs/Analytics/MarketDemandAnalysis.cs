
namespace SailNexus.DTOs.Analytics;

public class MarketDemandAnalysis
{
    public string Popularity { get; set; } = "";

    public string TargetMarket { get; set; } = "";

    public List<string> CompetitiveBoats { get; set; } = new();

    public string MarketPosition { get; set; } = "";

    public List<string> UniqueSellingPoints { get; set; } = new();

    public List<DemandTrend> DemandTrends { get; set; } = new();

    public BuyerDemographics BuyerDemographics { get; set; } = new();
}