namespace SailNexus.DTOs.Analytics;

public class OptimalPricingDto
{
    public decimal RecommendedPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public decimal QuickSalePrice { get; set; }
    public decimal PremiumPrice { get; set; }
    public string Strategy { get; set; } = string.Empty;
    public int EstimatedDaysToSale { get; set; }
}