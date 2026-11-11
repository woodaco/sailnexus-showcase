namespace SailNexus.DTOs.Analytics;

public class NicheMarketDto
{
    public string NicheName { get; set; } = string.Empty;
    public decimal MarketSize { get; set; }
    public decimal GrowthRate { get; set; }
    public decimal AverageMargin { get; set; }
    public List<string> KeyPlayers { get; set; } = new();
    public decimal EntryDifficulty { get; set; }
}