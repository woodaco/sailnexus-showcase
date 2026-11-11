using SailNexus.Models.Enums;

namespace SailNexus.DTOs.Boats;

public class SeasonalInsight
{
    public Season CurrentSeason { get; set; }
    public List<string> SeasonalTrends { get; set; } = new();
    public List<string> BuyingOpportunities { get; set; } = new();
    public List<string> AvoidanceAdvice { get; set; } = new();
    public decimal TypicalSeasonalDiscount { get; set; }
    public string BestBuyingTime { get; set; } = "";
    public string WorstBuyingTime { get; set; } = "";
    public List<RegionalSeasonality> RegionalVariations { get; set; } = new();
}