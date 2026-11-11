namespace SailNexus.DTOs.Boats;

public class RegionalSeasonality
{
    public string Region { get; set; } = "";
    public string Location { get; set; } = "";
    public decimal WinterDiscount { get; set; }
    public string PeakSeason { get; set; } = "";
    public decimal SeasonalVariance { get; set; }
    public string BestBuyingTime { get; set; } = "";
    public string BestBuyingMonths { get; set; } = "";
    public decimal TypicalDiscount { get; set; }
    public List<string> SeasonalFactors { get; set; } = new();
}