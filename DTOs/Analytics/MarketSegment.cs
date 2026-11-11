namespace SailNexus.DTOs.Analytics;

public class MarketSegment
{
    public string Name { get; set; } = string.Empty;
    public decimal AverageBudget { get; set; }
    public List<string> Preferences { get; set; } = new();
    public int Size { get; set; }
}