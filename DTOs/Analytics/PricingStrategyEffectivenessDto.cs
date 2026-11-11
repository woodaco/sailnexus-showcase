namespace SailNexus.DTOs.Analytics;

public class PricingStrategyEffectivenessDto
{
    public string DealerType { get; set; } = string.Empty;
    public string Strategy { get; set; } = string.Empty;
    public decimal SuccessRate { get; set; }
    public decimal AverageDaysToSale { get; set; }
    public decimal ProfitMargin { get; set; }
    public List<string> BestPractices { get; set; } = new();
}