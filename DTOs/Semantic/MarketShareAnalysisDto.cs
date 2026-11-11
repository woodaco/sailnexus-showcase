namespace SailNexus.DTOs.Semantic;

public class MarketShareAnalysisDto
{
    public decimal TotalMarketSize { get; set; }
    public Dictionary<string, decimal> CompetitorShares { get; set; } = new();
    public string MarketLeader { get; set; } = "";
    public decimal MarketConcentration { get; set; }
    public List<string> EmergingPlayers { get; set; } = new();
}