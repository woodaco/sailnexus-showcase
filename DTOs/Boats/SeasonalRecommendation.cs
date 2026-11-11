namespace SailNexus.DTOs.Boats;

public class SeasonalRecommendation
{
    public string Season { get; set; } = "";
    public decimal TypicalPriceChange { get; set; }
    public string Description { get; set; } = "";
    public List<string> Recommendations { get; set; } = new();
}