namespace SailNexus.DTOs.Semantic;

public class CompetitorMetricsDto
{
    public int TotalListings { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal PriceCompetitiveness { get; set; }
    public int DaysOnMarket { get; set; }
    public decimal InventoryTurnover { get; set; }
    public decimal CustomerSatisfaction { get; set; }
}